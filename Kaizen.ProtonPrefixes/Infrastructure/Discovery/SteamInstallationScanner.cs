// Why: Scans Linux host directories (traditional, Flatpak, XDG, VDF libraries) for Steam and Steam Linux Runtimes.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;
using Kaizen.ProtonPrefixes.Infrastructure.Parsing;

namespace Kaizen.ProtonPrefixes.Infrastructure.Discovery;

/// <summary>
/// Discovers Steam client roots, library folders, and Steam Linux Runtime containers on Linux.
/// </summary>
internal static class SteamInstallationScanner
{
    private static readonly (SteamLinuxRuntimeKind Kind, string FolderName, string AppId)[] ContainerRuntimes =
    [
        (SteamLinuxRuntimeKind.SteamRt4, "SteamLinuxRuntime_4", "4183110"),
        (SteamLinuxRuntimeKind.Sniper, "SteamLinuxRuntime_sniper", "1628350"),
        (SteamLinuxRuntimeKind.Soldier, "SteamLinuxRuntime_soldier", "1391110")
    ];

    public static IReadOnlyList<SteamInstallation> DiscoverSteamInstallations(
        IEnumerable<string>? additionalSteamPaths)
    {
        string home = LinuxPathUtilities.GetUserHomeDirectory();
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
                    candidateRoots.Add((LinuxPathUtilities.ExpandUserHome(extra), isFlatpak));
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

            string resolvedRoot = LinuxPathUtilities.ResolvePathFollowingSymlinks(candidate);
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

    public static SteamRuntimeInstallation? FindRuntime(
        SteamLinuxRuntimeKind kind,
        IEnumerable<string>? additionalSteamPaths)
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

        // Fallback: check UMU-managed runtime directories (e.g. ~/.local/share/umu/steamrt4).
        string xdgDataHome = LinuxPathUtilities.GetXdgDataHome(preferHostInFlatpak: true);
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
            return TryInspectSteamRuntime(Path.Combine(umuRoot, variant.Variant), kind, variant.AppId);
        }

        return null;
    }

    private static List<string> DiscoverSteamLibraryPaths(string steamRoot, string? steamApps)
    {
        var libraries = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void AddLibrary(string path)
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            string resolved = LinuxPathUtilities.ResolvePathFollowingSymlinks(path);
            if (seen.Add(resolved))
            {
                libraries.Add(resolved);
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

        foreach (string library in libraries)
        {
            string commonDir = Path.Combine(library, "steamapps", "common");
            foreach ((SteamLinuxRuntimeKind kind, string folder, string appId) in ContainerRuntimes)
            {
                if (runtimes.ContainsKey(kind))
                {
                    continue;
                }

                SteamRuntimeInstallation? inspected = TryInspectSteamRuntime(
                    Path.Combine(commonDir, folder),
                    kind,
                    appId);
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
                EntryPointPath: LinuxPathUtilities.ResolvePathFollowingSymlinks(scoutEntry),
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

        string resolvedRoot = LinuxPathUtilities.ResolvePathFollowingSymlinks(runtimeDir);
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
