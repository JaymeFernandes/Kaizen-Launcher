using Kaizen.ProtonPrefixes.Internal;
using Kaizen.ProtonPrefixes.Models;

namespace Kaizen.ProtonPrefixes.Proton;

/// <summary>
/// Discovers and validates Steam installations, Steam Linux Runtimes, UMU launchers, and Proton compatibility tools on Linux.
/// </summary>
public sealed class ProtonDiscovery
{
    private static readonly string[] SystemCompatibilityToolDirectories =
    [
        "/app/share/steam/compatibilitytools.d",
        "/usr/local/share/steam/compatibilitytools.d",
        "/usr/share/steam/compatibilitytools.d"
    ];

    private static readonly string[] WineLibSubdirectories =
    [
        "lib",
        "lib32",
        "lib64",
        "lib/i386-linux-gnu",
        "lib/x86_64-linux-gnu"
    ];

    /// <summary>
    /// Discovers Steam installations present on the Linux host (including traditional and Flatpak Steam).
    /// </summary>
    /// <param name="additionalSteamPaths">Optional extra Steam root directories to probe.</param>
    /// <returns>A read-only list of discovered Steam installations ordered by preference.</returns>
    public IReadOnlyList<SteamInstallation> DiscoverSteamInstallations(
        IEnumerable<string>? additionalSteamPaths = null)
    {
        string home = LinuxNative.GetUserHomeDirectory();
        var candidateRoots = new List<(string Path, bool IsFlatpak)>
        {
            (Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", "data", "Steam"), true),
            (Path.Combine(home, ".local", "share", "Steam"), false),
            (Path.Combine(home, ".steam", "debian-installation"), false),
            (Path.Combine(home, ".steam", "root"), false),
            (Path.Combine(home, ".steam", "steam"), false),
            (Path.Combine(home, ".steam"), false)
        };

        if (additionalSteamPaths is not null)
        {
            foreach (string extra in additionalSteamPaths)
            {
                if (!string.IsNullOrWhiteSpace(extra))
                {
                    bool isFlatpak = extra.Contains("com.valvesoftware.Steam", StringComparison.Ordinal);
                    candidateRoots.Add((LinuxNative.ExpandUserHome(extra), isFlatpak));
                }
            }
        }

        var seenRealPaths = new HashSet<string>(StringComparer.Ordinal);
        var discovered = new List<(SteamInstallation Installation, int Score)>();

        foreach ((string candidate, bool isFlatpak) in candidateRoots)
        {
            if (!Directory.Exists(candidate))
            {
                continue;
            }

            string resolvedRoot = LinuxNative.ResolvePathFollowingSymlinks(candidate);
            if (!seenRealPaths.Add(resolvedRoot))
            {
                continue;
            }

            string? steamApps = Directory.Exists(Path.Combine(resolvedRoot, "steamapps"))
                ? Path.Combine(resolvedRoot, "steamapps")
                : null;
            string? compatTools = Directory.Exists(Path.Combine(resolvedRoot, "compatibilitytools.d"))
                ? Path.Combine(resolvedRoot, "compatibilitytools.d")
                : null;

            if (steamApps is null && compatTools is null && !Directory.Exists(Path.Combine(resolvedRoot, "userdata")))
            {
                continue;
            }

            List<string> libraries = DiscoverSteamLibraryPaths(resolvedRoot, steamApps);
            Dictionary<SteamLinuxRuntimeKind, SteamRuntimeInstallation> runtimes =
                DiscoverSteamRuntimes(resolvedRoot, libraries);

            int score = (steamApps is not null ? 2 : 0) +
                        (Directory.Exists(Path.Combine(resolvedRoot, "userdata")) ? 1 : 0) +
                        (compatTools is not null ? 1 : 0);

            var installation = new SteamInstallation(
                RootPath: resolvedRoot,
                IsFlatpak: isFlatpak,
                SteamAppsPath: steamApps,
                CompatibilityToolsPath: compatTools,
                LibraryPaths: libraries,
                Runtimes: runtimes);

            discovered.Add((installation, score));
        }

        return discovered
            .OrderByDescending(item => item.Score)
            .Select(item => item.Installation)
            .ToArray();
    }

    /// <summary>
    /// Discovers all valid Proton installations across Steam libraries, <c>compatibilitytools.d</c>, UMU, and custom paths.
    /// </summary>
    /// <param name="additionalSearchPaths">Optional directories containing Proton folders (or a Proton folder directly).</param>
    /// <param name="additionalSteamPaths">Optional extra Steam root directories to inspect.</param>
    /// <returns>A read-only list of validated <see cref="ProtonInstallation"/> records.</returns>
    public IReadOnlyList<ProtonInstallation> DiscoverProtonInstallations(
        IEnumerable<string>? additionalSearchPaths = null,
        IEnumerable<string>? additionalSteamPaths = null)
    {
        var searchDirectories = new List<(string DirectoryPath, bool IsSteamCommon)>();
        var directCandidates = new List<string>();

        foreach (SteamInstallation steam in DiscoverSteamInstallations(additionalSteamPaths))
        {
            if (steam.CompatibilityToolsPath is not null)
            {
                searchDirectories.Add((steam.CompatibilityToolsPath, false));
            }

            foreach (string library in steam.LibraryPaths)
            {
                string commonDir = Path.Combine(library, "steamapps", "common");
                if (Directory.Exists(commonDir))
                {
                    searchDirectories.Add((commonDir, true));
                }
            }
        }

        string xdgDataHome = LinuxNative.GetXdgDataHome(preferHostInFlatpak: true);
        searchDirectories.Add((Path.Combine(xdgDataHome, "Steam", "compatibilitytools.d"), false));
        searchDirectories.Add((Path.Combine(xdgDataHome, "umu", "compatibilitytools"), false));

        string? umuFoldersPath = Environment.GetEnvironmentVariable("UMU_FOLDERS_PATH");
        if (!string.IsNullOrWhiteSpace(umuFoldersPath))
        {
            string expanded = Path.GetFullPath(LinuxNative.ExpandUserHome(umuFoldersPath));
            searchDirectories.Add((Path.Combine(expanded, "umu", "compatibilitytools"), false));
            searchDirectories.Add((Path.Combine(expanded, "Steam", "compatibilitytools.d"), false));
        }

        foreach (string sysDir in SystemCompatibilityToolDirectories)
        {
            searchDirectories.Add((sysDir, false));
        }

        if (additionalSearchPaths is not null)
        {
            foreach (string extra in additionalSearchPaths)
            {
                if (string.IsNullOrWhiteSpace(extra))
                {
                    continue;
                }

                string expanded = Path.GetFullPath(LinuxNative.ExpandUserHome(extra));
                if (!Directory.Exists(expanded))
                {
                    continue;
                }

                if (IsLikelyProtonDirectory(expanded))
                {
                    directCandidates.Add(expanded);
                }
                else
                {
                    searchDirectories.Add((expanded, false));
                }
            }
        }

        var seenRoots = new HashSet<string>(StringComparer.Ordinal);
        var installations = new List<ProtonInstallation>();

        foreach (string candidate in directCandidates)
        {
            if (TryInspectInstallation(candidate, out ProtonInstallation? found, isSteamCommon: false) &&
                found is not null &&
                seenRoots.Add(found.RootPath))
            {
                installations.Add(found);
            }
        }

        foreach ((string dir, bool isSteamCommon) in searchDirectories)
        {
            if (!Directory.Exists(dir))
            {
                continue;
            }

            IEnumerable<string> subDirs;
            try
            {
                subDirs = Directory.EnumerateDirectories(dir);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (string subDir in subDirs.OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
            {
                if (TryInspectInstallation(subDir, out ProtonInstallation? found, isSteamCommon) &&
                    found is not null &&
                    seenRoots.Add(found.RootPath))
                {
                    installations.Add(found);
                }
            }
        }

        return installations;
    }

    /// <summary>
    /// Validates and inspects a Proton installation at the specified directory path.
    /// </summary>
    /// <param name="protonPath">Path to the Proton directory.</param>
    /// <returns>The inspected <see cref="ProtonInstallation"/>.</returns>
    /// <exception cref="ProtonInstallationException">Thrown when the path is not a valid Proton installation.</exception>
    public ProtonInstallation InspectInstallation(string protonPath)
    {
        if (string.IsNullOrWhiteSpace(protonPath))
        {
            throw new ProtonInstallationException("Proton path cannot be null or empty.", protonPath);
        }

        if (!TryInspectInstallation(protonPath, out ProtonInstallation? installation, isSteamCommon: false) ||
            installation is null)
        {
            throw new ProtonInstallationException(
                $"The directory '{protonPath}' is not a valid Proton compatibility tool installation.",
                protonPath);
        }

        return installation;
    }

    /// <summary>
    /// Attempts to validate and inspect a Proton installation directory.
    /// </summary>
    /// <param name="protonPath">Path to the candidate Proton directory.</param>
    /// <param name="installation">When this method returns <see langword="true"/>, contains the inspected installation.</param>
    /// <returns><see langword="true"/> if the directory is a valid Proton installation; otherwise <see langword="false"/>.</returns>
    public bool TryInspectInstallation(string protonPath, out ProtonInstallation? installation)
    {
        return TryInspectInstallation(protonPath, out installation, isSteamCommon: false);
    }

    /// <summary>
    /// Finds a Steam Linux Runtime installation matching the requested <see cref="SteamLinuxRuntimeKind"/>.
    /// </summary>
    /// <param name="kind">The runtime kind to locate.</param>
    /// <param name="additionalSteamPaths">Optional extra Steam root paths to search.</param>
    /// <returns>The matching <see cref="SteamRuntimeInstallation"/>, or <see langword="null"/> if not found.</returns>
    public SteamRuntimeInstallation? FindRuntime(
        SteamLinuxRuntimeKind kind,
        IEnumerable<string>? additionalSteamPaths = null)
    {
        if (kind is SteamLinuxRuntimeKind.None or SteamLinuxRuntimeKind.Unknown)
        {
            return null;
        }

        foreach (SteamInstallation steam in DiscoverSteamInstallations(additionalSteamPaths))
        {
            if (steam.Runtimes.TryGetValue(kind, out SteamRuntimeInstallation? runtime))
            {
                return runtime;
            }
        }

        // Also check UMU managed runtime directories (for example ~/.local/share/umu/steamrt4).
        string xdgDataHome = LinuxNative.GetXdgDataHome(preferHostInFlatpak: true);
        string umuRoot = Path.Combine(xdgDataHome, "umu");
        (string Variant, string AppId)? umuVariant = kind switch
        {
            SteamLinuxRuntimeKind.Soldier => ("steamrt2", "1391110"),
            SteamLinuxRuntimeKind.Sniper => ("steamrt3", "1628350"),
            SteamLinuxRuntimeKind.SteamRt4 => ("steamrt4", "4183110"),
            SteamLinuxRuntimeKind.SteamRt4Arm64 => ("steamrt4-arm64", "4185400"),
            _ => null
        };

        if (umuVariant is { } variant)
        {
            string runtimeDir = Path.Combine(umuRoot, variant.Variant);
            SteamRuntimeInstallation? runtime = TryInspectSteamRuntime(runtimeDir, kind, variant.AppId);
            if (runtime is not null)
            {
                return runtime;
            }
        }

        return null;
    }

    /// <summary>
    /// Discovers the <c>umu-run</c> executable on the system, if installed.
    /// </summary>
    /// <param name="explicitPath">Optional explicit path to check first.</param>
    /// <returns>The resolved path to <c>umu-run</c>, or <see langword="null"/> if not found.</returns>
    public string? DiscoverUmuLauncher(string? explicitPath = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            string resolved = LinuxNative.ResolvePathFollowingSymlinks(explicitPath);
            return File.Exists(resolved) ? resolved : null;
        }

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (string dir in pathEnv.Split(':', StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = Path.Combine(dir, "umu-run");
                if (File.Exists(candidate))
                {
                    return LinuxNative.ResolvePathFollowingSymlinks(candidate);
                }
            }
        }

        string[] fallbacks =
        [
            "/app/bin/umu-run",
            "/usr/bin/umu-run",
            Path.Combine(LinuxNative.GetXdgDataHome(preferHostInFlatpak: true), "umu", "launcher", "umu-run")
        ];

        foreach (string fallback in fallbacks)
        {
            if (File.Exists(fallback))
            {
                return LinuxNative.ResolvePathFollowingSymlinks(fallback);
            }
        }

        return null;
    }

    private static bool TryInspectInstallation(
        string protonPath,
        out ProtonInstallation? installation,
        bool isSteamCommon)
    {
        installation = null;
        if (string.IsNullOrWhiteSpace(protonPath))
        {
            return false;
        }

        string expanded = Path.GetFullPath(LinuxNative.ExpandUserHome(protonPath));
        if (!Directory.Exists(expanded))
        {
            return false;
        }

        string resolvedRoot = LinuxNative.ResolvePathFollowingSymlinks(expanded);
        if (!Directory.Exists(resolvedRoot))
        {
            return false;
        }

        string toolManifestPath = Path.Combine(resolvedRoot, "toolmanifest.vdf");
        string protonScriptPath = Path.Combine(resolvedRoot, "proton");
        string? commandLine = null;
        string? layerName = null;
        string? requireToolAppId = null;
        bool hasValidToolManifest = false;

        if (File.Exists(toolManifestPath))
        {
            try
            {
                VdfParser.VdfSection root = VdfParser.ParseFile(toolManifestPath);
                VdfParser.VdfSection? manifest = root.GetSection("manifest");
                if (manifest is not null)
                {
                    layerName = manifest.GetString("compatmanager_layer_name");
                    commandLine = manifest.GetString("commandline");
                    requireToolAppId = manifest.GetString("require_tool_appid");

                    bool isProtonLayer =
                        (layerName?.Contains("proton", StringComparison.OrdinalIgnoreCase) ?? false) ||
                        (commandLine?.Contains("proton", StringComparison.OrdinalIgnoreCase) ?? false);

                    if (!isProtonLayer)
                    {
                        return false;
                    }

                    hasValidToolManifest = true;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
            {
                return false;
            }
        }

        string distPath = ResolveDistributionDirectory(resolvedRoot);
        string? wineBin = File.Exists(Path.Combine(distPath, "bin", "wine"))
            ? Path.Combine(distPath, "bin", "wine")
            : null;
        string? wine64Bin = File.Exists(Path.Combine(distPath, "bin", "wine64"))
            ? Path.Combine(distPath, "bin", "wine64")
            : null;
        string? wineserverBin = File.Exists(Path.Combine(distPath, "bin", "wineserver"))
            ? Path.Combine(distPath, "bin", "wineserver")
            : null;
        string? defaultPfx = Directory.Exists(Path.Combine(distPath, "share", "default_pfx"))
            ? Path.Combine(distPath, "share", "default_pfx")
            : null;

        if (!hasValidToolManifest)
        {
            // Fallback for custom local Proton builds missing toolmanifest.vdf: require 'proton' script and Wine dist.
            if (!File.Exists(protonScriptPath) || (wineBin is null && wine64Bin is null))
            {
                return false;
            }
        }
        else if (!File.Exists(protonScriptPath))
        {
            return false;
        }

        string name = Path.GetFileName(resolvedRoot);
        string displayName = ReadDisplayName(resolvedRoot) ?? name;
        string? version = ReadVersionFile(resolvedRoot);
        SteamLinuxRuntimeKind runtimeKind = MapRuntimeKind(requireToolAppId);
        ProtonFlavor flavor = ClassifyFlavor(name, displayName, resolvedRoot, isSteamCommon);
        bool supportsWin32 = DetectWin32Support(resolvedRoot, distPath);

        installation = new ProtonInstallation
        {
            Name = name,
            DisplayName = displayName,
            RootPath = resolvedRoot,
            ProtonExecutablePath = protonScriptPath,
            DistributionPath = distPath,
            WineBinaryPath = wineBin,
            Wine64BinaryPath = wine64Bin,
            WineserverBinaryPath = wineserverBin,
            DefaultPrefixPath = defaultPfx,
            Version = version,
            Flavor = flavor,
            RequiredRuntime = runtimeKind,
            RequiredToolAppId = requireToolAppId,
            CommandLineTemplate = commandLine,
            CompatManagerLayerName = layerName,
            SupportsWin32 = supportsWin32
        };

        return true;
    }

    private static bool IsLikelyProtonDirectory(string directory)
    {
        return File.Exists(Path.Combine(directory, "toolmanifest.vdf")) ||
               File.Exists(Path.Combine(directory, "proton"));
    }

    private static string ResolveDistributionDirectory(string protonRoot)
    {
        string files = Path.Combine(protonRoot, "files");
        if (Directory.Exists(files))
        {
            return files;
        }

        string dist = Path.Combine(protonRoot, "dist");
        if (Directory.Exists(dist))
        {
            return dist;
        }

        return protonRoot;
    }

    private static string? ReadDisplayName(string protonRoot)
    {
        string compatVdf = Path.Combine(protonRoot, "compatibilitytool.vdf");
        if (!File.Exists(compatVdf))
        {
            return null;
        }

        try
        {
            VdfParser.VdfSection root = VdfParser.ParseFile(compatVdf);
            VdfParser.VdfSection? tools = root
                .GetSection("compatibilitytools")
                ?.GetSection("compat_tools");

            if (tools is null)
            {
                return null;
            }

            foreach (object value in tools.Values)
            {
                if (value is VdfParser.VdfSection toolSection)
                {
                    string? displayName = toolSection.GetString("display_name");
                    if (!string.IsNullOrWhiteSpace(displayName))
                    {
                        return displayName;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
        }

        return null;
    }

    private static string? ReadVersionFile(string protonRoot)
    {
        string versionFile = Path.Combine(protonRoot, "version");
        if (!File.Exists(versionFile))
        {
            return null;
        }

        try
        {
            string? line = File.ReadLines(versionFile).FirstOrDefault();
            return string.IsNullOrWhiteSpace(line) ? null : line.Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static SteamLinuxRuntimeKind MapRuntimeKind(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId))
        {
            return SteamLinuxRuntimeKind.None;
        }

        return appId.Trim() switch
        {
            "1391110" => SteamLinuxRuntimeKind.Soldier,
            "1628350" => SteamLinuxRuntimeKind.Sniper,
            "4183110" => SteamLinuxRuntimeKind.SteamRt4,
            "4185400" => SteamLinuxRuntimeKind.SteamRt4Arm64,
            _ => SteamLinuxRuntimeKind.Unknown
        };
    }

    private static ProtonFlavor ClassifyFlavor(
        string name,
        string displayName,
        string resolvedRoot,
        bool isSteamCommon)
    {
        if (name.Contains("GE-Proton", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Proton-GE", StringComparison.OrdinalIgnoreCase) ||
            displayName.Contains("GE-Proton", StringComparison.OrdinalIgnoreCase))
        {
            return ProtonFlavor.GeProton;
        }

        bool looksOfficialName =
            name.StartsWith("Proton ", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Proton", StringComparison.OrdinalIgnoreCase);

        if (isSteamCommon || (looksOfficialName && resolvedRoot.Contains("/steamapps/common/", StringComparison.Ordinal)))
        {
            return ProtonFlavor.OfficialValve;
        }

        return ProtonFlavor.Custom;
    }

    private static bool DetectWin32Support(string protonRoot, string distPath)
    {
        string[] roots = [protonRoot, distPath];
        bool has64Bit = false;

        foreach (string root in roots.Distinct(StringComparer.Ordinal))
        {
            foreach (string libSubdir in WineLibSubdirectories)
            {
                string wineDir = Path.Combine(root, libSubdir, "wine");
                if (File.Exists(Path.Combine(wineDir, "i386-unix", "ntdll.so")))
                {
                    return true;
                }

                if (File.Exists(Path.Combine(wineDir, "x86_64-unix", "ntdll.so")) ||
                    File.Exists(Path.Combine(wineDir, "aarch64-unix", "ntdll.so")))
                {
                    has64Bit = true;
                }
            }
        }

        return !has64Bit;
    }

    private static List<string> DiscoverSteamLibraryPaths(string steamRoot, string? steamApps)
    {
        var libraries = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void AddLibrary(string path)
        {
            if (Directory.Exists(path))
            {
                string resolved = LinuxNative.ResolvePathFollowingSymlinks(path);
                if (seen.Add(resolved))
                {
                    libraries.Add(resolved);
                }
            }
        }

        AddLibrary(steamRoot);

        if (steamApps is null)
        {
            return libraries;
        }

        string libraryFoldersVdf = Path.Combine(steamApps, "libraryfolders.vdf");
        if (!File.Exists(libraryFoldersVdf))
        {
            return libraries;
        }

        try
        {
            VdfParser.VdfSection root = VdfParser.ParseFile(libraryFoldersVdf);
            VdfParser.VdfSection? folders = root.GetSection("libraryfolders");
            if (folders is not null)
            {
                foreach (object entry in folders.Values)
                {
                    if (entry is VdfParser.VdfSection folderSection)
                    {
                        string? path = folderSection.GetString("path");
                        if (!string.IsNullOrWhiteSpace(path))
                        {
                            AddLibrary(path);
                        }
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
        }

        return libraries;
    }

    private static Dictionary<SteamLinuxRuntimeKind, SteamRuntimeInstallation> DiscoverSteamRuntimes(
        string steamRoot,
        IReadOnlyList<string> libraries)
    {
        var runtimes = new Dictionary<SteamLinuxRuntimeKind, SteamRuntimeInstallation>();

        (SteamLinuxRuntimeKind Kind, string FolderName, string AppId)[] containerRuntimes =
        [
            (SteamLinuxRuntimeKind.SteamRt4, "SteamLinuxRuntime_4", "4183110"),
            (SteamLinuxRuntimeKind.Sniper, "SteamLinuxRuntime_sniper", "1628350"),
            (SteamLinuxRuntimeKind.Soldier, "SteamLinuxRuntime_soldier", "1391110")
        ];

        foreach (string library in libraries)
        {
            string commonDir = Path.Combine(library, "steamapps", "common");
            foreach ((SteamLinuxRuntimeKind kind, string folder, string appId) in containerRuntimes)
            {
                if (runtimes.ContainsKey(kind))
                {
                    continue;
                }

                string runtimeDir = Path.Combine(commonDir, folder);
                SteamRuntimeInstallation? inspected = TryInspectSteamRuntime(runtimeDir, kind, appId);
                if (inspected is not null)
                {
                    runtimes[kind] = inspected;
                }
            }
        }

        string scoutEntry = Path.Combine(steamRoot, "ubuntu12_32", "steam-runtime", "run.sh");
        if (File.Exists(scoutEntry))
        {
            runtimes[SteamLinuxRuntimeKind.Scout] = new SteamRuntimeInstallation(
                Kind: SteamLinuxRuntimeKind.Scout,
                AppId: null,
                RootPath: Path.Combine(steamRoot, "ubuntu12_32", "steam-runtime"),
                EntryPointPath: LinuxNative.ResolvePathFollowingSymlinks(scoutEntry),
                CommandLineTemplate: null);
        }

        return runtimes;
    }

    private static SteamRuntimeInstallation? TryInspectSteamRuntime(
        string runtimeDir,
        SteamLinuxRuntimeKind kind,
        string appId)
    {
        if (!Directory.Exists(runtimeDir))
        {
            return null;
        }

        string resolvedRoot = LinuxNative.ResolvePathFollowingSymlinks(runtimeDir);
        string entryPoint = Path.Combine(resolvedRoot, "_v2-entry-point");
        if (!File.Exists(entryPoint))
        {
            return null;
        }

        string? commandLineTemplate = null;
        string manifestPath = Path.Combine(resolvedRoot, "toolmanifest.vdf");
        if (File.Exists(manifestPath))
        {
            try
            {
                VdfParser.VdfSection root = VdfParser.ParseFile(manifestPath);
                commandLineTemplate = root.GetSection("manifest")?.GetString("commandline");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
            {
            }
        }

        return new SteamRuntimeInstallation(
            Kind: kind,
            AppId: appId,
            RootPath: resolvedRoot,
            EntryPointPath: entryPoint,
            CommandLineTemplate: commandLineTemplate);
    }
}
