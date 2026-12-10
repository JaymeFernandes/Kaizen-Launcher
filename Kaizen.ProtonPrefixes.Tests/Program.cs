using System.Diagnostics;
using Kaizen.ProtonPrefixes.Core.Environment;
using Kaizen.ProtonPrefixes.Core.Prefixes;
using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Exceptions;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Domain.Options;
using Kaizen.ProtonPrefixes.Infrastructure.Discovery;
using Kaizen.ProtonPrefixes.Infrastructure.Execution;
using Kaizen.ProtonPrefixes.Infrastructure.Inspection;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;
using Kaizen.ProtonPrefixes.Infrastructure.Parsing;

namespace Kaizen.ProtonPrefixes.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    public static async Task<int> Main()
    {
        var tests = new (string Name, Func<Task> Run)[]
        {
            ("VdfParser parses manifests, comments, escapes, and duplicates", TestVdfParser),
            ("ProtonDiscovery classifies Official, GE-Proton, Custom, and Steam runtimes", TestProtonAndSteamDiscovery),
            ("ProtonDiscovery inspects system Proton if installed", TestSystemProtonInspectionIfPresent),
            ("PrefixInspector detects ProtonCompatData, pfx subpath, SymlinkedProton, TraditionalWine, and symlink escapes", TestPrefixLayoutDetectionAndValidation),
            ("ProtonEnvironmentBuilder sets required variables, merges overrides, and removes missing DBUS socket", TestEnvironmentBuilder),
            ("ProtonPrefixManager Create, GetPrefixes, Initialize, Run, PathConversion, ChangeProton, Destroy, Delete lifecycle (with spaces in paths)", TestFullPrefixLifecycleWithSpaces),
            ("ProtonPrefix enforces Win32 runner support check", TestWin32SupportValidation),
            ("ProtonPrefixManager detects active processes, throws PrefixInUseException, and stops them cleanly", TestActiveProcessDetectionAndStop),
            ("Cancellation terminates process tree cleanly without orphan processes", TestCancellationNoOrphans),
            ("Steam Linux Runtime wrapping and UMU launcher backend work as expected", TestSteamRuntimeAndUmuBackends),
            ("CommandBuilder, CommandConfig, and ProcessRunner separate config from execution cleanly", TestCommandBuilderAndProcessRunner),
            ("CommandBuilder supports %command% templates, quoted user arguments, and sandbox wrapping", TestLaunchTemplatesAndSandboxWrapping)
        };

        foreach ((string name, Func<Task> run) in tests)
        {
            try
            {
                await run();
                _passed++;
                Console.WriteLine($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                _failed++;
                Console.Error.WriteLine($"[FAIL] {name}");
                Console.Error.WriteLine(ex);
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Results: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static Task TestVdfParser()
    {
        const string sample = """
            // Comment line
            "manifest"
            {
              "version" "2"
              "commandline" "/proton %verb%"
              "require_tool_appid" "1628350"
              "compatmanager_layer_name" "proton"
              "escaped" "C:\\Program Files\\Game \"Test\"\nLine2"
            }
            """;

        VdfParser.VdfSection root = VdfParser.Parse(sample);
        VdfParser.VdfSection? manifest = root.GetSection("MANIFEST");
        Assert(manifest is not null, "Manifest section should be parsed case-insensitively.");
        AssertEqual("2", manifest!.GetString("version"));
        AssertEqual("/proton %verb%", manifest.GetString("commandline"));
        AssertEqual("1628350", manifest.GetString("require_tool_appid"));
        AssertEqual("proton", manifest.GetString("compatmanager_layer_name"));
        AssertEqual("C:\\Program Files\\Game \"Test\"\nLine2", manifest.GetString("escaped"));
        return Task.CompletedTask;
    }

    private static Task TestProtonAndSteamDiscovery()
    {
        using var temp = new TempDirectory();

        // Create mock Steam root with libraryfolders.vdf, compat tool, official Proton, and Sniper runtime.
        string steamRoot = Path.Combine(temp.Path, "Steam");
        string extraLibrary = Path.Combine(temp.Path, "ExtraLibrary");
        string steamApps = Path.Combine(steamRoot, "steamapps");
        string compatTools = Path.Combine(steamRoot, "compatibilitytools.d");
        Directory.CreateDirectory(steamApps);
        Directory.CreateDirectory(compatTools);
        Directory.CreateDirectory(Path.Combine(extraLibrary, "steamapps", "common"));

        File.WriteAllText(Path.Combine(steamApps, "libraryfolders.vdf"), $$"""
            "libraryfolders"
            {
              "0"
              {
                "path" "{{steamRoot.Replace("\\", "\\\\")}}"
              }
              "1"
              {
                "path" "{{extraLibrary.Replace("\\", "\\\\")}}"
              }
            }
            """);

        string sniperDir = Path.Combine(steamApps, "common", "SteamLinuxRuntime_sniper");
        Directory.CreateDirectory(sniperDir);
        WriteExecutableScript(Path.Combine(sniperDir, "_v2-entry-point"), "#!/bin/sh\nshift\nexec \"$@\"\n");
        File.WriteAllText(Path.Combine(sniperDir, "toolmanifest.vdf"), """
            "manifest"
            {
              "version" "2"
              "commandline" "/_v2-entry-point --verb=%verb% --"
              "compatmanager_layer_name" "container-runtime"
            }
            """);

        string officialProton = CreateFakeProton(
            Path.Combine(extraLibrary, "steamapps", "common", "Proton 9.0"),
            displayName: "Proton 9.0",
            version: "1700000000 proton-9.0-4",
            requireToolAppId: "1628350",
            useDistLayout: false,
            include32BitWine: false);

        string geProton = CreateFakeProton(
            Path.Combine(compatTools, "GE-Proton9-20"),
            displayName: "GE-Proton9-20",
            version: "1700000001 GE-Proton9-20",
            requireToolAppId: "1628350",
            useDistLayout: false,
            include32BitWine: true);

        string customProton = CreateFakeProton(
            Path.Combine(temp.Path, "custom", "My Custom Proton"),
            displayName: "My Custom Proton",
            version: "custom-1.0",
            requireToolAppId: null,
            useDistLayout: true,
            include32BitWine: true);

        var discovery = new ProtonDiscovery();
        IReadOnlyList<SteamInstallation> steamInstallations = discovery.DiscoverSteamInstallations([steamRoot]);
        SteamInstallation? mockSteam = steamInstallations.FirstOrDefault(s => s.RootPath == steamRoot);
        Assert(mockSteam is not null, "Mock Steam installation should be discovered.");
        Assert(mockSteam!.LibraryPaths.Contains(extraLibrary), "Extra library from libraryfolders.vdf should be discovered.");
        Assert(mockSteam.Runtimes.ContainsKey(SteamLinuxRuntimeKind.Sniper), "Sniper runtime should be discovered.");

        IReadOnlyList<ProtonInstallation> protons = discovery.DiscoverProtonInstallations(
            additionalSearchPaths: [Path.Combine(temp.Path, "custom")],
            additionalSteamPaths: [steamRoot]);

        ProtonInstallation? foundOfficial = protons.FirstOrDefault(p => p.RootPath == officialProton);
        ProtonInstallation? foundGe = protons.FirstOrDefault(p => p.RootPath == geProton);
        ProtonInstallation? foundCustom = protons.FirstOrDefault(p => p.RootPath == customProton);

        Assert(foundOfficial is not null, "Official Proton should be discovered.");
        AssertEqual(ProtonFlavor.OfficialValve, foundOfficial!.Flavor);
        AssertEqual(SteamLinuxRuntimeKind.Sniper, foundOfficial.RequiredRuntime);
        Assert(!foundOfficial.SupportsWin32, "64-bit-only Proton should report SupportsWin32=false.");

        Assert(foundGe is not null, "GE-Proton should be discovered.");
        AssertEqual(ProtonFlavor.GeProton, foundGe!.Flavor);
        Assert(foundGe.SupportsWin32, "Proton with i386-unix/ntdll.so should report SupportsWin32=true.");

        Assert(foundCustom is not null, "Custom Proton with spaces in path should be discovered.");
        AssertEqual(ProtonFlavor.Custom, foundCustom!.Flavor);
        AssertEqual(SteamLinuxRuntimeKind.None, foundCustom.RequiredRuntime);
        AssertEqual(Path.Combine(customProton, "dist"), foundCustom.DistributionPath);

        // Sniper container runtime directory must NOT be mistaken for Proton.
        Assert(!discovery.TryInspectInstallation(sniperDir, out _), "Container runtime must not validate as Proton.");
        return Task.CompletedTask;
    }

    private static Task TestSystemProtonInspectionIfPresent()
    {
        const string systemProton = "/usr/share/steam/compatibilitytools.d/proton-cachyos-slr";
        if (!Directory.Exists(systemProton))
        {
            return Task.CompletedTask;
        }

        var discovery = new ProtonDiscovery();
        ProtonInstallation inspected = discovery.InspectInstallation(systemProton);
        AssertEqual(SteamLinuxRuntimeKind.SteamRt4, inspected.RequiredRuntime);
        AssertEqual(ProtonFlavor.Custom, inspected.Flavor);
        Assert(File.Exists(inspected.ProtonExecutablePath), "proton script should exist.");
        return Task.CompletedTask;
    }

    private static Task TestPrefixLayoutDetectionAndValidation()
    {
        using var temp = new TempDirectory();

        // 1. Proton compatdata layout (uninitialized vs initialized)
        string compatRoot = Path.Combine(temp.Path, "steamapps", "compatdata", "123456");
        string pfx = Path.Combine(compatRoot, "pfx");
        Directory.CreateDirectory(Path.Combine(pfx, "drive_c", "windows", "system32"));
        Directory.CreateDirectory(Path.Combine(pfx, "dosdevices"));
        File.CreateSymbolicLink(Path.Combine(pfx, "dosdevices", "c:"), "../drive_c");

        ProtonPrefixInfo uninit = PrefixInspector.Default.Inspect(compatRoot);
        AssertEqual(PrefixLayoutKind.ProtonCompatData, uninit.LayoutKind);
        Assert(uninit.IsValid, "Compatdata with pfx/drive_c should be valid.");
        Assert(!uninit.IsInitialized, "Without system.reg/user.reg/kernel32.dll, IsInitialized must be false.");
        AssertEqual("123456", uninit.SteamAppId);

        // Passing pfx directly should promote RootPath to compatRoot.
        ProtonPrefixInfo viaPfx = PrefixInspector.Default.Inspect(pfx);
        AssertEqual(compatRoot, viaPfx.RootPath);
        AssertEqual(pfx, viaPfx.WinePrefixPath);

        // Add initialization files.
        File.WriteAllText(Path.Combine(pfx, "system.reg"), "WINE REGISTRY Version 2\n;; All keys relative to \\\\Machine\n\n#arch=win64\n");
        File.WriteAllText(Path.Combine(pfx, "user.reg"), "WINE REGISTRY Version 2\n");
        File.WriteAllBytes(Path.Combine(pfx, "drive_c", "windows", "system32", "kernel32.dll"), [0x4D, 0x5A]);
        File.WriteAllText(Path.Combine(compatRoot, "version"), "9.0-4\n");
        File.WriteAllText(Path.Combine(compatRoot, "config_info"), "9.0-4\n/opt/proton/GE-Proton9-20/files/share/fonts/\n/opt/proton/GE-Proton9-20/files/lib/\n/home/user/.local/share/Steam\n");

        ProtonPrefixInfo init = PrefixInspector.Default.Inspect(compatRoot);
        Assert(init.IsInitialized, "Prefix with registry hives, kernel32.dll, and dosdevices/c: should be initialized.");
        AssertEqual(PrefixArchitecture.Win64, init.Architecture);
        AssertEqual("9.0-4", init.ProtonVersion);
        AssertEqual("/opt/proton/GE-Proton9-20", init.ConfiguredProtonPath);

        // 2. Symlinked UMU layout (pfx -> .)
        string umuRoot = Path.Combine(temp.Path, "umu-prefix");
        Directory.CreateDirectory(Path.Combine(umuRoot, "drive_c"));
        File.CreateSymbolicLink(Path.Combine(umuRoot, "pfx"), ".");
        ProtonPrefixInfo umuInfo = PrefixInspector.Default.Inspect(umuRoot);
        AssertEqual(PrefixLayoutKind.SymlinkedProton, umuInfo.LayoutKind);
        AssertEqual(umuRoot, umuInfo.WinePrefixPath);
        Assert(umuInfo.IsValid, "UMU symlinked prefix should be valid.");

        // 3. Traditional Wine layout
        string wineRoot = Path.Combine(temp.Path, "wine-prefix");
        Directory.CreateDirectory(Path.Combine(wineRoot, "drive_c"));
        File.WriteAllText(Path.Combine(wineRoot, "system.reg"), "WINE REGISTRY Version 2\n#arch=win32\n");
        ProtonPrefixInfo wineInfo = PrefixInspector.Default.Inspect(wineRoot);
        AssertEqual(PrefixLayoutKind.TraditionalWine, wineInfo.LayoutKind);
        AssertEqual(PrefixArchitecture.Win32, wineInfo.Architecture);

        // 4. Symlink escape detection
        string escapedRoot = Path.Combine(temp.Path, "escaped-prefix");
        string outsideTarget = Path.Combine(temp.Path, "outside");
        Directory.CreateDirectory(escapedRoot);
        Directory.CreateDirectory(outsideTarget);
        File.CreateSymbolicLink(Path.Combine(escapedRoot, "pfx"), outsideTarget);
        ProtonPrefixInfo escapedInfo = PrefixInspector.Default.Inspect(escapedRoot);
        Assert(!escapedInfo.IsValid, "Symlinked pfx pointing outside prefix root must fail validation.");
        Assert(escapedInfo.ValidationError is not null, "ValidationError should explain symlink escape.");

        return Task.CompletedTask;
    }

    private static Task TestEnvironmentBuilder()
    {
        using var temp = new TempDirectory();
        string protonDir = CreateFakeProton(
            Path.Combine(temp.Path, "Proton Test"),
            displayName: "Proton Test",
            version: "10.0-1",
            requireToolAppId: null,
            useDistLayout: false,
            include32BitWine: false);

        var discovery = new ProtonDiscovery();
        ProtonInstallation proton = discovery.InspectInstallation(protonDir);
        ProtonPrefixLayout layout = PrefixInspector.Default.DetectLayout(Path.Combine(temp.Path, "my prefix"));

        var baseEnv = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["PATH"] = "/usr/bin:/bin",
            ["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=/tmp/definitely-missing-dbus-socket-12345",
            ["WINEDLLOVERRIDES"] = "winemenubuilder.exe=d"
        };

        var launchOptions = new ProtonLaunchOptions
        {
            Verb = ProtonVerb.RunInPrefix,
            InstallPath = Path.Combine(temp.Path, "Game Dir"),
            GameId = "umu-12345",
            SteamAppId = "12345",
            Store = "egs",
            Architecture = PrefixArchitecture.Wow64,
            EnableProtonLog = true,
            ProtonLogDirectory = Path.Combine(temp.Path, "logs"),
            DllOverrides = "d3d11=n,b",
            EnvironmentVariables = new Dictionary<string, string> { ["CUSTOM_KEY"] = "custom_value" }
        };

        Dictionary<string, string?> env = ProtonEnvironmentBuilder.Build(layout, proton, launchOptions, runtime: null, baseEnv);

        AssertEqual(layout.RootPath, env["STEAM_COMPAT_DATA_PATH"]);
        AssertEqual(layout.WinePrefixPath, env["WINEPREFIX"]);
        AssertEqual(proton.RootPath, env["PROTONPATH"]);
        AssertEqual("runinprefix", env["PROTON_VERB"]);
        AssertEqual("umu-12345", env["GAMEID"]);
        AssertEqual("umu-12345", env["UMU_ID"]);
        AssertEqual("12345", env["SteamAppId"]);
        AssertEqual("egs", env["STORE"]);
        AssertEqual("1", env["PROTON_USE_WOW64"]);
        AssertEqual("wow64", env["WINEARCH"]);
        AssertEqual("1", env["PROTON_LOG"]);
        AssertEqual("winemenubuilder.exe=d;d3d11=n,b", env["WINEDLLOVERRIDES"]);
        AssertEqual("custom_value", env["CUSTOM_KEY"]);
        Assert(!env.ContainsKey("DBUS_SESSION_BUS_ADDRESS"), "Missing session bus socket should be removed.");

        return Task.CompletedTask;
    }

    private static async Task TestFullPrefixLifecycleWithSpaces()
    {
        using var temp = new TempDirectory();
        string prefixesRoot = Path.Combine(temp.Path, "Kaizen Prefixes");
        string protonV1 = CreateFakeProton(
            Path.Combine(temp.Path, "Protons", "GE-Proton 9-1"),
            displayName: "GE-Proton 9-1",
            version: "9.0-1",
            requireToolAppId: null,
            useDistLayout: false,
            include32BitWine: false);
        string protonV2 = CreateFakeProton(
            Path.Combine(temp.Path, "Protons", "GE-Proton 10-0"),
            displayName: "GE-Proton 10-0",
            version: "10.0-0",
            requireToolAppId: null,
            useDistLayout: true,
            include32BitWine: false);

        var manager = new ProtonPrefixManager(new ProtonPrefixManagerOptions
        {
            PrefixesRootPath = prefixesRoot,
            UseSteamRuntimeIfAvailable = false
        });

        ProtonPrefix prefix = await manager.CreateAsync(new PrefixOptions
        {
            Name = "My Space Game",
            ProtonPath = protonV1
        });

        Assert(prefix.IsValid(), "Created prefix should be valid.");
        Assert(!prefix.IsInitialized(), "Created prefix should not yet be initialized.");

        IReadOnlyList<ProtonPrefix> listed = await manager.GetPrefixesAsync();
        AssertEqual(1, listed.Count);
        AssertEqual("My Space Game", listed[0].Name);

        ProtonProcessResult initRes = await prefix.InitializeAsync();
        Assert(initRes.Success, "InitializeAsync should succeed.");
        Assert(prefix.IsInitialized(), "Prefix should be initialized after InitializeAsync.");

        ProtonPrefixInfo info = await prefix.GetInfoAsync();
        AssertEqual(PrefixArchitecture.Win64, info.Architecture);
        AssertEqual("9.0-1", info.ProtonVersion);
        AssertEqual(protonV1, info.ConfiguredProtonPath);

        // Test RunInPrefixAsync with arguments containing spaces
        ProtonProcessResult runRes = await prefix.RunInPrefixAsync(
            "echo-args",
            ["arg with spaces", "second \"arg\""]);
        Assert(runRes.Success, "RunInPrefixAsync should succeed.");
        Assert(runRes.StandardOutput.Contains("VERB=runinprefix", StringComparison.Ordinal), "Expected runinprefix verb.");
        Assert(runRes.StandardOutput.Contains("ARG=arg with spaces", StringComparison.Ordinal), "Argument with spaces must be preserved intact.");
        Assert(runRes.StandardOutput.Contains("ARG=second \"arg\"", StringComparison.Ordinal), "Argument with quotes must be preserved intact.");

        // Test getcompatpath / getnativepath
        string winPath = await prefix.ConvertToWindowsPathAsync("/home/test/some file.exe");
        AssertEqual("Z:\\home\\test\\some file.exe", winPath);
        string unixPath = await prefix.ConvertToLinuxPathAsync("C:\\windows\\system32");
        AssertEqual(Path.Combine(prefix.WinePrefixPath, "drive_c", "windows", "system32"), unixPath);

        // Test ChangeProtonAsync upgrades prefix
        await prefix.ChangeProtonAsync(protonV2, upgradeIfInitialized: true);
        ProtonPrefixInfo upgradedInfo = await prefix.GetInfoAsync();
        AssertEqual("10.0-0", upgradedInfo.ProtonVersion);
        AssertEqual(protonV2, upgradedInfo.ConfiguredProtonPath);

        // Test DestroyProtonFilesAsync removes version & tracked_files while keeping drive_c
        await prefix.DestroyProtonFilesAsync();
        Assert(!File.Exists(prefix.Layout.VersionFilePath), "version should be removed by destroyprefix.");
        Assert(!File.Exists(prefix.Layout.TrackedFilesPath), "tracked_files should be removed by destroyprefix.");
        Assert(Directory.Exists(prefix.Layout.DriveCPath), "drive_c must be preserved by destroyprefix.");

        // Test DeleteAsync removes directory
        await manager.DeleteAsync(prefix);
        Assert(!Directory.Exists(prefix.RootPath), "DeleteAsync should remove prefix directory.");
        AssertEqual(0, (await manager.GetPrefixesAsync()).Count);
    }

    private static async Task TestWin32SupportValidation()
    {
        using var temp = new TempDirectory();
        string proton64Only = CreateFakeProton(
            Path.Combine(temp.Path, "Proton64"),
            displayName: "Proton64",
            version: "9.0-0",
            requireToolAppId: null,
            useDistLayout: false,
            include32BitWine: false);

        var manager = new ProtonPrefixManager(new ProtonPrefixManagerOptions
        {
            PrefixesRootPath = Path.Combine(temp.Path, "prefixes")
        });

        bool threw = false;
        try
        {
            _ = await manager.CreateAsync(new PrefixOptions
            {
                Name = "Win32Fail",
                ProtonPath = proton64Only,
                Architecture = PrefixArchitecture.Win32
            });
        }
        catch (ProtonPrefixException)
        {
            threw = true;
        }

        Assert(threw, "Creating a Win32 prefix with a 64-bit-only Proton should throw ProtonPrefixException.");
    }

    private static async Task TestActiveProcessDetectionAndStop()
    {
        using var temp = new TempDirectory();
        string prefixesRoot = Path.Combine(temp.Path, "prefixes");
        string protonDir = CreateFakeProton(
            Path.Combine(temp.Path, "Proton"),
            displayName: "Proton",
            version: "9.0",
            requireToolAppId: null,
            useDistLayout: false,
            include32BitWine: false);

        var manager = new ProtonPrefixManager(new ProtonPrefixManagerOptions
        {
            PrefixesRootPath = prefixesRoot
        });

        ProtonPrefix prefix = await manager.CreateAsync(new PrefixOptions
        {
            Name = "ActiveGame",
            ProtonPath = protonDir
        });

        var startInfo = new ProcessStartInfo
        {
            FileName = "/bin/sleep",
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add("30");
        startInfo.Environment["WINEPREFIX"] = prefix.WinePrefixPath;

        using var holder = Process.Start(startInfo)!;
        try
        {
            await Task.Delay(100);
            Assert(prefix.HasActiveProcesses(), "Prefix should detect live process holding WINEPREFIX.");

            bool threwInUse = false;
            try
            {
                await manager.DeleteAsync(prefix, stopRunningProcesses: false);
            }
            catch (PrefixInUseException ex)
            {
                threwInUse = ex.ActiveProcessIds.Contains(holder.Id);
            }
            Assert(threwInUse, "DeleteAsync without stopRunningProcesses must throw PrefixInUseException.");

            await manager.DeleteAsync(prefix, stopRunningProcesses: true);
            await holder.WaitForExitAsync();
            Assert(!Directory.Exists(prefix.RootPath), "Prefix directory should be deleted after stopping processes.");
        }
        finally
        {
            if (!holder.HasExited)
            {
                holder.Kill(entireProcessTree: true);
            }
        }
    }

    private static async Task TestCancellationNoOrphans()
    {
        using var temp = new TempDirectory();
        string prefixesRoot = Path.Combine(temp.Path, "prefixes");
        string markerPidFile = Path.Combine(temp.Path, "child.pid");
        string protonDir = CreateFakeProton(
            Path.Combine(temp.Path, "ProtonCancel"),
            displayName: "ProtonCancel",
            version: "9.0",
            requireToolAppId: null,
            useDistLayout: false,
            include32BitWine: false,
            childPidFile: markerPidFile);

        var manager = new ProtonPrefixManager(new ProtonPrefixManagerOptions
        {
            PrefixesRootPath = prefixesRoot,
            UseSteamRuntimeIfAvailable = false
        });

        ProtonPrefix prefix = await manager.CreateAsync(new PrefixOptions
        {
            Name = "CancelTest",
            ProtonPath = protonDir
        });

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));
        bool cancelled = false;
        try
        {
            await prefix.RunAsync("spawn-and-wait", cancellationToken: cts.Token);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        Assert(cancelled, "RunAsync should throw OperationCanceledException when cancelled.");
        Assert(File.Exists(markerPidFile), "Fake proton script should have spawned its child process.");

        int childPid = int.Parse(File.ReadAllText(markerPidFile).Trim());
        await Task.Delay(200);
        bool isAlive = false;
        string statPath = $"/proc/{childPid}/stat";
        if (File.Exists(statPath))
        {
            string statText = File.ReadAllText(statPath);
            int closeParen = statText.LastIndexOf(')');
            char state = closeParen >= 0 && closeParen + 2 < statText.Length ? statText[closeParen + 2] : '?';
            isAlive = state != 'Z' && state != 'X';
        }
        Assert(!isAlive, $"Child process {childPid} should have been terminated (no live orphans).");
    }

    private static async Task TestSteamRuntimeAndUmuBackends()
    {
        using var temp = new TempDirectory();

        string steamRoot = Path.Combine(temp.Path, "Steam");
        string sniperDir = Path.Combine(steamRoot, "steamapps", "common", "SteamLinuxRuntime_sniper");
        Directory.CreateDirectory(sniperDir);
        WriteExecutableScript(
            Path.Combine(sniperDir, "_v2-entry-point"),
            """
            #!/usr/bin/env python3
            import os, subprocess, sys
            sep = sys.argv.index("--")
            print("SLR_ARGS=" + "|".join(sys.argv[1:sep]))
            sys.exit(subprocess.call(sys.argv[sep + 1:]))
            """);
        File.WriteAllText(Path.Combine(sniperDir, "toolmanifest.vdf"), """
            "manifest"
            {
              "version" "2"
              "commandline" "/_v2-entry-point --verb=%verb% --"
              "compatmanager_layer_name" "container-runtime"
            }
            """);

        string protonDir = CreateFakeProton(
            Path.Combine(temp.Path, "Proton9"),
            displayName: "Proton 9",
            version: "9.0-4",
            requireToolAppId: "1628350",
            useDistLayout: false,
            include32BitWine: false);

        string fakeUmu = Path.Combine(temp.Path, "umu-run");
        WriteExecutableScript(
            fakeUmu,
            """
            #!/usr/bin/env python3
            import os, sys
            print("UMU_PROTON=" + os.environ.get("PROTONPATH", ""))
            print("UMU_PREFIX=" + os.environ.get("WINEPREFIX", ""))
            print("UMU_GAMEID=" + os.environ.get("GAMEID", ""))
            print("UMU_ARGS=" + "|".join(sys.argv[1:]))
            sys.exit(0)
            """);

        var manager = new ProtonPrefixManager(new ProtonPrefixManagerOptions
        {
            PrefixesRootPath = Path.Combine(temp.Path, "prefixes"),
            AdditionalSteamPaths = [steamRoot],
            UmuLauncherPath = fakeUmu,
            UseSteamRuntimeIfAvailable = true
        });

        ProtonPrefix prefix = await manager.CreateAsync(new PrefixOptions
        {
            Name = "RuntimeGame",
            ProtonPath = protonDir
        });

        ProtonProcessResult slrInit = await prefix.InitializeAsync(new PrefixInitializeOptions
        {
            ExecutionBackend = ProtonExecutionBackend.DirectProton,
            UseSteamRuntimeIfAvailable = true,
            SteamClientInstallPath = steamRoot
        });

        Assert(slrInit.Success, "SLR-wrapped InitializeAsync should succeed.");
        Assert(slrInit.StandardOutput.Contains("SLR_ARGS=--verb=waitforexitandrun", StringComparison.Ordinal), "SLR entry point should receive --verb=waitforexitandrun.");
        Assert(prefix.IsInitialized(), "Prefix initialized via SLR should be initialized.");

        ProtonProcessResult umuRun = await prefix.RunAsync(
            "/opt/game/Game Launcher.exe",
            ["--windowed"],
            new ProtonLaunchOptions
            {
                ExecutionBackend = ProtonExecutionBackend.UmuLauncher,
                GameId = "umu-999"
            });

        Assert(umuRun.Success, "UMU backend RunAsync should succeed.");
        Assert(umuRun.StandardOutput.Contains($"UMU_PROTON={protonDir}", StringComparison.Ordinal), "UMU should receive PROTONPATH.");
        Assert(umuRun.StandardOutput.Contains($"UMU_PREFIX={prefix.WinePrefixPath}", StringComparison.Ordinal), "UMU should receive WINEPREFIX.");
        Assert(umuRun.StandardOutput.Contains("UMU_GAMEID=umu-999", StringComparison.Ordinal), "UMU should receive GAMEID.");
        Assert(umuRun.StandardOutput.Contains("UMU_ARGS=/opt/game/Game Launcher.exe|--windowed", StringComparison.Ordinal), "UMU should receive unmangled arguments.");
    }

    private static async Task TestCommandBuilderAndProcessRunner()
    {
        using var temp = new TempDirectory();
        string scriptPath = Path.Combine(temp.Path, "inspect-command.sh");
        WriteExecutableScript(
            scriptPath,
            """
            #!/bin/sh
            echo "PWD=$(pwd)"
            echo "VAR=${KAIZEN_TEST_VAR:-unset}"
            echo "ARGS=$*"
            echo "ERR_LINE" >&2
            """);

        var builder = new CommandBuilder()
            .WithFileName(scriptPath)
            .WithArguments("initial")
            .WithWorkingDirectory(temp.Path)
            .WithEnvironmentVariable("KAIZEN_TEST_VAR", "first");

        // Edit builder freely before Build() and verify CommandConfig immutability.
        CommandConfig firstConfig = builder.Build();
        builder
            .WithArguments("-q", "12345", "dll")
            .WithEnvironmentVariable("KAIZEN_TEST_VAR", "edited");

        AssertEqual(1, firstConfig.Arguments.Count);
        AssertEqual("initial", firstConfig.Arguments[0]);
        AssertEqual("first", firstConfig.EnvironmentVariables["KAIZEN_TEST_VAR"]);

        CommandConfig editedConfig = builder.Build();
        AssertEqual(3, editedConfig.Arguments.Count);
        AssertEqual("edited", editedConfig.EnvironmentVariables["KAIZEN_TEST_VAR"]);

        var runner = new ProcessRunner();
        ProtonProcessResult result = await runner.RunAsync(editedConfig, CancellationToken.None);

        Assert(result.Success, "ProcessRunner should run built CommandConfig cleanly.");
        Assert(result.StandardOutput.Contains($"PWD={temp.Path}", StringComparison.Ordinal), "WorkingDirectory should be applied.");
        Assert(result.StandardOutput.Contains("VAR=edited", StringComparison.Ordinal), "EnvironmentVariables should be applied.");
        Assert(result.StandardOutput.Contains("ARGS=-q 12345 dll", StringComparison.Ordinal), "Arguments should be passed in order.");
        Assert(result.StandardError.Contains("ERR_LINE", StringComparison.Ordinal), "StandardError should be captured when redirected.");

        // Disabling redirection should skip capturing streams without throwing.
        CommandConfig unredirected = new CommandBuilder(editedConfig)
            .WithStandardOutputRedirect(false)
            .WithStandardErrorRedirect(false)
            .Build();

        ProtonProcessResult quietResult = await runner.RunAsync(unredirected, CancellationToken.None);
        Assert(quietResult.Success, "Unredirected command should still exit successfully.");
        AssertEqual(string.Empty, quietResult.StandardOutput);
        AssertEqual(string.Empty, quietResult.StandardError);
    }

    private static async Task TestLaunchTemplatesAndSandboxWrapping()
    {
        using var temp = new TempDirectory();

        // 1. Verify POSIX-like quoting and escaping in CommandLineParser.
        IReadOnlyList<string> parsed = CommandLineParser.SplitArguments(
            "MANGOHUD=1 gamemoderun %command% -dx11 \"--title=My Game\" 'literal spaces' escaped\\ arg");
        AssertEqual(7, parsed.Count);
        AssertEqual("MANGOHUD=1", parsed[0]);
        AssertEqual("gamemoderun", parsed[1]);
        AssertEqual("%command%", parsed[2]);
        AssertEqual("-dx11", parsed[3]);
        AssertEqual("--title=My Game", parsed[4]);
        AssertEqual("literal spaces", parsed[5]);
        AssertEqual("escaped arg", parsed[6]);

        bool threwQuoteError = false;
        try
        {
            _ = CommandLineParser.SplitArguments("unclosed \"quote");
        }
        catch (FormatException)
        {
            threwQuoteError = true;
        }
        Assert(threwQuoteError, "Unterminated quote should throw FormatException.");

        // 2. Verify ApplyLaunchTemplate with %command% + KEY=VALUE + WrapWith sandbox layer.
        CommandConfig wrapped = new CommandBuilder()
            .WithFileName("/opt/proton/proton")
            .WithArguments("waitforexitandrun", "/games/Game.exe")
            .ApplyLaunchTemplate("MANGOHUD=1 gamemoderun -- %command% --windowed \"--save=Slot 1\"")
            .WrapWith("bwrap", "--unshare-net", "--ro-bind", "/usr", "/usr", "--")
            .Build();

        AssertEqual("bwrap", wrapped.FileName);
        AssertEqual("1", wrapped.EnvironmentVariables["MANGOHUD"]);
        string expectedChain = string.Join("|", new[]
        {
            "--unshare-net", "--ro-bind", "/usr", "/usr", "--",
            "gamemoderun", "--",
            "/opt/proton/proton", "waitforexitandrun", "/games/Game.exe",
            "--windowed", "--save=Slot 1"
        });
        AssertEqual(expectedChain, string.Join("|", wrapped.Arguments));

        // 3. Verify ApplyLaunchTemplate without %command% appends user arguments directly.
        CommandConfig plainExtraArgs = new CommandBuilder()
            .WithFileName("/games/Game.exe")
            .WithArguments("-base")
            .ApplyLaunchTemplate("-novid \"--name=Player One\"")
            .Build();
        AssertEqual("/games/Game.exe", plainExtraArgs.FileName);
        AssertEqual("-base|-novid|--name=Player One", string.Join("|", plainExtraArgs.Arguments));

        // 4. End-to-end test inside ProtonPrefix with a mock sandbox + wrapper script and %command%.
        string wrapperScript = Path.Combine(temp.Path, "fake-wrapper.sh");
        WriteExecutableScript(
            wrapperScript,
            """
            #!/usr/bin/env python3
            import os, subprocess, sys
            print("SANDBOX_ENV=" + os.environ.get("KAIZEN_SANDBOX", ""))
            sep = sys.argv.index("--")
            print("SANDBOX_FLAGS=" + "|".join(sys.argv[1:sep]))
            sys.exit(subprocess.call(sys.argv[sep + 1:]))
            """);

        string protonDir = CreateFakeProton(
            Path.Combine(temp.Path, "ProtonTemplate"),
            displayName: "ProtonTemplate",
            version: "9.0",
            requireToolAppId: null,
            useDistLayout: false,
            include32BitWine: false);

        var manager = new ProtonPrefixManager(new ProtonPrefixManagerOptions
        {
            PrefixesRootPath = Path.Combine(temp.Path, "prefixes"),
            UseSteamRuntimeIfAvailable = false
        });

        ProtonPrefix prefix = await manager.CreateAsync(new PrefixOptions
        {
            Name = "SandboxGame",
            ProtonPath = protonDir
        });

        ProtonProcessResult result = await prefix.RunInPrefixAsync(
            "echo-args",
            ["--base-arg"],
            new ProtonLaunchOptions
            {
                LaunchCommandTemplate = $"KAIZEN_SANDBOX=enabled {wrapperScript} --net=none -- %command% --user-flag \"quoted user arg\"",
                TransformCommand = cmd => new CommandBuilder(cmd)
                    .WrapWith(wrapperScript, "--outer-sandbox", "--")
                    .Build()
            });

        Assert(result.Success, "Sandboxed Proton run with %command% template should succeed.");
        Assert(result.StandardOutput.Contains("SANDBOX_ENV=enabled", StringComparison.Ordinal), "Leading KEY=VALUE should be applied to environment.");
        Assert(result.StandardOutput.Contains("SANDBOX_FLAGS=--outer-sandbox", StringComparison.Ordinal), "Outer sandbox wrapper should execute first.");
        Assert(result.StandardOutput.Contains("SANDBOX_FLAGS=--net=none", StringComparison.Ordinal), "Inner %command% wrapper should execute second.");
        Assert(result.StandardOutput.Contains("ARG=--base-arg", StringComparison.Ordinal), "Original target argument should be preserved.");
        Assert(result.StandardOutput.Contains("ARG=--user-flag", StringComparison.Ordinal), "User trailing flag after %command% should be preserved.");
        Assert(result.StandardOutput.Contains("ARG=quoted user arg", StringComparison.Ordinal), "Quoted user argument after %command% should be preserved intact.");
    }

    private static string CreateFakeProton(
        string rootDir,
        string displayName,
        string version,
        string? requireToolAppId,
        bool useDistLayout,
        bool include32BitWine,
        string? childPidFile = null)
    {
        Directory.CreateDirectory(rootDir);
        string distName = useDistLayout ? "dist" : "files";
        string distDir = Path.Combine(rootDir, distName);
        Directory.CreateDirectory(Path.Combine(distDir, "bin"));
        Directory.CreateDirectory(Path.Combine(distDir, "lib", "wine", "x86_64-unix"));
        Directory.CreateDirectory(Path.Combine(distDir, "share", "fonts"));
        File.WriteAllBytes(Path.Combine(distDir, "lib", "wine", "x86_64-unix", "ntdll.so"), [0x7F, 0x45, 0x4C, 0x46]);

        if (include32BitWine)
        {
            Directory.CreateDirectory(Path.Combine(distDir, "lib", "wine", "i386-unix"));
            File.WriteAllBytes(Path.Combine(distDir, "lib", "wine", "i386-unix", "ntdll.so"), [0x7F, 0x45, 0x4C, 0x46]);
        }

        File.WriteAllText(Path.Combine(rootDir, "version"), version + "\n");

        string requireLine = requireToolAppId is not null
            ? $"  \"require_tool_appid\" \"{requireToolAppId}\"\n"
            : string.Empty;
        File.WriteAllText(Path.Combine(rootDir, "toolmanifest.vdf"),
            "\"manifest\"\n{\n  \"version\" \"2\"\n  \"commandline\" \"/proton %verb%\"\n" +
            requireLine +
            "  \"compatmanager_layer_name\" \"proton\"\n}\n");

        File.WriteAllText(Path.Combine(rootDir, "compatibilitytool.vdf"), $$"""
            "compatibilitytools"
            {
              "compat_tools"
              {
                "fake"
                {
                  "install_path" "."
                  "display_name" "{{displayName}}"
                }
              }
            }
            """);

        WriteExecutableScript(Path.Combine(distDir, "bin", "wineserver"), "#!/bin/sh\nexit 0\n");
        WriteExecutableScript(Path.Combine(distDir, "bin", "wine"), "#!/bin/sh\nexit 0\n");

        string pidFileLine = childPidFile is not null
            ? $"CHILD_PID_FILE='{childPidFile}'"
            : "CHILD_PID_FILE=''";

        string protonScript = $$"""
            #!/usr/bin/env python3
            import os
            import subprocess
            import sys
            import time

            {{pidFileLine}}
            compat = os.environ["STEAM_COMPAT_DATA_PATH"]
            client_install = os.environ["STEAM_COMPAT_CLIENT_INSTALL_PATH"]
            assert client_install
            verb = sys.argv[1]
            target = sys.argv[2] if len(sys.argv) > 2 else ""
            args = sys.argv[3:]
            pfx = os.path.join(compat, "pfx")
            dist_dir = os.path.join(os.path.dirname(os.path.abspath(__file__)), "{{distName}}")

            if verb in ("run", "waitforexitandrun"):
                os.makedirs(os.path.join(pfx, "drive_c", "windows", "system32"), exist_ok=True)
                os.makedirs(os.path.join(pfx, "dosdevices"), exist_ok=True)
                c_link = os.path.join(pfx, "dosdevices", "c:")
                if not os.path.lexists(c_link):
                    os.symlink("../drive_c", c_link)
                with open(os.path.join(pfx, "system.reg"), "w") as f:
                    f.write("WINE REGISTRY Version 2\n#arch=win64\n")
                with open(os.path.join(pfx, "user.reg"), "w") as f:
                    f.write("WINE REGISTRY Version 2\n")
                with open(os.path.join(pfx, "drive_c", "windows", "system32", "kernel32.dll"), "wb") as f:
                    f.write(b"MZ")
                with open(os.path.join(compat, "version"), "w") as f:
                    f.write("{{version}}\n")
                with open(os.path.join(compat, "config_info"), "w") as f:
                    f.write("{{version}}\n" + os.path.join(dist_dir, "share", "fonts") + "/\n" + os.path.join(dist_dir, "lib") + "/\n" + client_install + "\n")
                with open(os.path.join(compat, "tracked_files"), "w") as f:
                    f.write("drive_c/windows/system32/kernel32.dll\n")
                if target == "spawn-and-wait":
                    child = subprocess.Popen(["/bin/sleep", "60"])
                    if CHILD_PID_FILE:
                        with open(CHILD_PID_FILE, "w") as pf:
                            pf.write(str(child.pid))
                    time.sleep(60)
                sys.exit(0)

            if verb == "runinprefix":
                print(f"VERB={verb}")
                for a in args:
                    print(f"ARG={a}")
                sys.exit(0)

            if verb == "getcompatpath":
                print("Z:" + target.replace("/", "\\"))
                sys.exit(0)

            if verb == "getnativepath":
                rel = target[3:].replace("\\", "/") if target.startswith("C:\\") else target
                print(os.path.join(pfx, "drive_c", rel))
                sys.exit(0)

            if verb == "destroyprefix":
                for name in ("tracked_files", "version"):
                    p = os.path.join(compat, name)
                    if os.path.exists(p):
                        os.remove(p)
                sys.exit(0)

            sys.exit(1)
            """;

        WriteExecutableScript(Path.Combine(rootDir, "proton"), protonScript);
        return LinuxPathUtilities.ResolvePathFollowingSymlinks(rootDir);
    }

    private static void WriteExecutableScript(string path, string content)
    {
        File.WriteAllText(path, content);
        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Assertion failed: {message}");
        }
    }

    private static void AssertEqual<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Assertion failed: expected <{expected}>, got <{actual}>.");
        }
    }

    private sealed class TempDirectory : IDisposable
    {
        public string Path { get; }

        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"kaizen-proton-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Path))
                {
                    Directory.Delete(Path, recursive: true);
                }
            }
            catch
            {
            }
        }
    }
}
