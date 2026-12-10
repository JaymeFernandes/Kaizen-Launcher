// Why: Scans compatibility tool directories, validates Proton VDF manifests, classifies flavors, and locates umu-run.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;
using Kaizen.ProtonPrefixes.Infrastructure.Parsing;

namespace Kaizen.ProtonPrefixes.Infrastructure.Discovery;

/// <summary>
/// Discovers, validates, and classifies Proton builds and UMU launcher binaries.
/// </summary>
internal static class ProtonBuildScanner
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

    public static IReadOnlyList<ProtonInstallation> DiscoverProtonInstallations(
        IReadOnlyList<SteamInstallation> steamInstallations,
        IEnumerable<string>? additionalSearchPaths)
    {
        var searchDirectories = new List<(string DirectoryPath, bool IsSteamCommon)>();
        var directCandidates = new List<string>();

        foreach (SteamInstallation steam in steamInstallations)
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

        string xdgDataHome = LinuxPathUtilities.GetXdgDataHome(preferHostInFlatpak: true);
        searchDirectories.Add((Path.Combine(xdgDataHome, "Steam", "compatibilitytools.d"), false));
        searchDirectories.Add((Path.Combine(xdgDataHome, "umu", "compatibilitytools"), false));

        string? umuFoldersPath = Environment.GetEnvironmentVariable("UMU_FOLDERS_PATH");
        if (!string.IsNullOrWhiteSpace(umuFoldersPath))
        {
            string expanded = Path.GetFullPath(LinuxPathUtilities.ExpandUserHome(umuFoldersPath));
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

                string expanded = Path.GetFullPath(LinuxPathUtilities.ExpandUserHome(extra));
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

    public static bool TryInspectInstallation(
        string protonPath,
        out ProtonInstallation? installation,
        bool isSteamCommon)
    {
        installation = null;
        if (string.IsNullOrWhiteSpace(protonPath))
        {
            return false;
        }

        string expanded = Path.GetFullPath(LinuxPathUtilities.ExpandUserHome(protonPath));
        if (!Directory.Exists(expanded))
        {
            return false;
        }

        string resolvedRoot = LinuxPathUtilities.ResolvePathFollowingSymlinks(expanded);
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

        // Step 1: Parse toolmanifest.vdf to distinguish Proton compatibility tools from container runtimes.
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

        // Step 2: Locate the Wine distribution subtree (files/, dist/, or root) and binaries.
        string distPath = ResolveDistributionDirectory(resolvedRoot);
        string? wineBin = FileIfExists(Path.Combine(distPath, "bin", "wine"));
        string? wine64Bin = FileIfExists(Path.Combine(distPath, "bin", "wine64"));
        string? wineserverBin = FileIfExists(Path.Combine(distPath, "bin", "wineserver"));
        string? defaultPfx = DirectoryIfExists(Path.Combine(distPath, "share", "default_pfx"));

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
            Version = ReadVersionFile(resolvedRoot),
            Flavor = ClassifyFlavor(name, displayName, resolvedRoot, isSteamCommon),
            RequiredRuntime = MapRuntimeKind(requireToolAppId),
            RequiredToolAppId = requireToolAppId,
            CommandLineTemplate = commandLine,
            CompatManagerLayerName = layerName,
            SupportsWin32 = DetectWin32Support(resolvedRoot, distPath)
        };

        return true;
    }

    public static string? DiscoverUmuLauncher(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            string resolved = LinuxPathUtilities.ResolvePathFollowingSymlinks(explicitPath);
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
                    return LinuxPathUtilities.ResolvePathFollowingSymlinks(candidate);
                }
            }
        }

        string[] fallbacks =
        [
            "/app/bin/umu-run",
            "/usr/bin/umu-run",
            Path.Combine(LinuxPathUtilities.GetXdgDataHome(preferHostInFlatpak: true), "umu", "launcher", "umu-run")
        ];

        foreach (string fallback in fallbacks)
        {
            if (File.Exists(fallback))
            {
                return LinuxPathUtilities.ResolvePathFollowingSymlinks(fallback);
            }
        }

        return null;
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

    private static string? FileIfExists(string path) => File.Exists(path) ? path : null;

    private static string? DirectoryIfExists(string path) => Directory.Exists(path) ? path : null;
}
