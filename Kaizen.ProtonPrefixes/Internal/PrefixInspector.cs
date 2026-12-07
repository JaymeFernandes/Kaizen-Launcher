using Kaizen.ProtonPrefixes.Models;

namespace Kaizen.ProtonPrefixes.Internal;

internal static class PrefixInspector
{
    public static ProtonPrefixLayout DetectLayout(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string normalized = LinuxNative.TrimTrailingSeparator(
            Path.GetFullPath(LinuxNative.ExpandUserHome(path)));

        if (normalized == "/")
        {
            return BuildLayout(PrefixLayoutKind.Unknown, normalized, normalized);
        }

        // If caller pointed directly at the inner "pfx" directory inside a compatdata root,
        // promote the parent to RootPath when Proton metadata or symlink markers exist.
        if (string.Equals(Path.GetFileName(normalized), "pfx", StringComparison.Ordinal))
        {
            string? parent = Path.GetDirectoryName(normalized);
            if (!string.IsNullOrEmpty(parent) && parent != "/")
            {
                bool parentHasProtonMetadata = HasProtonMetadataFiles(parent);
                if (parentHasProtonMetadata || IsSymlinkPointingToParent(normalized, parent))
                {
                    return DetectLayout(parent);
                }
            }
        }

        string pfxCandidate = Path.Combine(normalized, "pfx");
        if (Directory.Exists(pfxCandidate))
        {
            var pfxInfo = new DirectoryInfo(pfxCandidate);
            if (pfxInfo.LinkTarget is not null)
            {
                string resolvedTarget = LinuxNative.ResolvePathFollowingSymlinks(pfxCandidate);
                string resolvedRoot = LinuxNative.ResolvePathFollowingSymlinks(normalized);
                if (string.Equals(resolvedTarget, resolvedRoot, StringComparison.Ordinal))
                {
                    return BuildLayout(PrefixLayoutKind.SymlinkedProton, normalized, normalized);
                }

                // Symlinked pfx pointing somewhere inside RootPath or elsewhere.
                return BuildLayout(PrefixLayoutKind.ProtonCompatData, normalized, pfxCandidate);
            }

            return BuildLayout(PrefixLayoutKind.ProtonCompatData, normalized, pfxCandidate);
        }

        // Check if pfx is a broken symlink before falling back.
        if (File.Exists(pfxCandidate) || new DirectoryInfo(pfxCandidate).LinkTarget is not null)
        {
            return BuildLayout(PrefixLayoutKind.ProtonCompatData, normalized, pfxCandidate);
        }

        if (HasProtonMetadataFiles(normalized) && !Directory.Exists(Path.Combine(normalized, "drive_c")))
        {
            return BuildLayout(PrefixLayoutKind.ProtonCompatData, normalized, pfxCandidate);
        }

        if (Directory.Exists(Path.Combine(normalized, "drive_c")) ||
            File.Exists(Path.Combine(normalized, "system.reg")))
        {
            return BuildLayout(PrefixLayoutKind.TraditionalWine, normalized, normalized);
        }

        return BuildLayout(PrefixLayoutKind.Unknown, normalized, pfxCandidate);
    }

    public static bool ValidateLayout(ProtonPrefixLayout layout, out string? error)
    {
        if (layout.RootPath == "/" || layout.WinePrefixPath == "/")
        {
            error = "Prefix path cannot be the filesystem root.";
            return false;
        }

        if (!Directory.Exists(layout.RootPath))
        {
            error = $"Prefix root directory does not exist: {layout.RootPath}";
            return false;
        }

        if (layout.LayoutKind == PrefixLayoutKind.Unknown)
        {
            error = $"Directory does not contain a recognized Proton or Wine prefix structure: {layout.RootPath}";
            return false;
        }

        string resolvedRoot = LinuxNative.ResolvePathFollowingSymlinks(layout.RootPath);

        if (layout.LayoutKind == PrefixLayoutKind.ProtonCompatData)
        {
            var pfxInfo = new DirectoryInfo(layout.WinePrefixPath);
            if (!pfxInfo.Exists)
            {
                error = $"Missing 'pfx' directory at: {layout.WinePrefixPath}";
                return false;
            }

            if (pfxInfo.LinkTarget is not null)
            {
                string resolvedPfx = LinuxNative.ResolvePathFollowingSymlinks(layout.WinePrefixPath);
                if (!IsPathInsideOrEqual(resolvedPfx, resolvedRoot))
                {
                    error = $"The 'pfx' symlink escapes the prefix root directory: {resolvedPfx}";
                    return false;
                }
            }
        }

        if (!Directory.Exists(layout.DriveCPath))
        {
            error = $"Missing 'drive_c' directory at: {layout.DriveCPath}";
            return false;
        }

        var driveCInfo = new DirectoryInfo(layout.DriveCPath);
        if (driveCInfo.LinkTarget is not null)
        {
            string resolvedWinePrefix = LinuxNative.ResolvePathFollowingSymlinks(layout.WinePrefixPath);
            string resolvedDriveC = LinuxNative.ResolvePathFollowingSymlinks(layout.DriveCPath);
            if (!IsPathInsideOrEqual(resolvedDriveC, resolvedWinePrefix))
            {
                error = $"The 'drive_c' symlink escapes the prefix directory: {resolvedDriveC}";
                return false;
            }
        }

        error = null;
        return true;
    }

    public static bool IsInitialized(ProtonPrefixLayout layout)
    {
        if (!ValidateLayout(layout, out _))
        {
            return false;
        }

        if (!File.Exists(layout.SystemRegistryPath) ||
            !File.Exists(layout.UserRegistryPath) ||
            !File.Exists(layout.Kernel32Path))
        {
            return false;
        }

        // Verify dosdevices/c: exists as a directory or symlink.
        string dosDeviceC = Path.Combine(layout.DosDevicesPath, "c:");
        if (!Directory.Exists(dosDeviceC) && new DirectoryInfo(dosDeviceC).LinkTarget is null)
        {
            return false;
        }

        return true;
    }

    public static PrefixArchitecture ReadArchitecture(string systemRegistryPath)
    {
        if (!File.Exists(systemRegistryPath))
        {
            return PrefixArchitecture.Unknown;
        }

        try
        {
            using var reader = new StreamReader(systemRegistryPath);
            for (int i = 0; i < 20; i++)
            {
                string? line = reader.ReadLine();
                if (line is null)
                {
                    break;
                }

                string trimmed = line.Trim();
                if (string.Equals(trimmed, "#arch=win64", StringComparison.Ordinal))
                {
                    return PrefixArchitecture.Win64;
                }

                if (string.Equals(trimmed, "#arch=win32", StringComparison.Ordinal))
                {
                    return PrefixArchitecture.Win32;
                }

                if (trimmed.StartsWith('['))
                {
                    break;
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return PrefixArchitecture.Unknown;
    }

    public static string? ReadProtonVersion(string versionFilePath)
    {
        if (!File.Exists(versionFilePath))
        {
            return null;
        }

        try
        {
            string? firstLine = File.ReadLines(versionFilePath).FirstOrDefault();
            return string.IsNullOrWhiteSpace(firstLine) ? null : firstLine.Trim();
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static string? ReadConfiguredProtonPath(string configInfoPath)
    {
        if (!File.Exists(configInfoPath))
        {
            return null;
        }

        try
        {
            string[] lines = File.ReadAllLines(configInfoPath);
            if (lines.Length < 3)
            {
                return null;
            }

            // Proton config_info format:
            // line 0: CURRENT_PREFIX_VERSION
            // line 1: g_proton.fonts_dir (e.g. <proton>/files/share/fonts/ or <proton>/dist/share/fonts/)
            // line 2: g_proton.lib_dir   (e.g. <proton>/files/lib/ or <proton>/dist/lib/)
            string fontsLine = lines[1].Trim().TrimEnd('/');
            if (fontsLine.EndsWith("/share/fonts", StringComparison.Ordinal))
            {
                string distOrRoot = fontsLine[..^"/share/fonts".Length];
                return StripDistOrFilesSuffix(distOrRoot);
            }

            string libLine = lines[2].Trim().TrimEnd('/');
            if (libLine.EndsWith("/lib", StringComparison.Ordinal))
            {
                string distOrRoot = libLine[..^"/lib".Length];
                return StripDistOrFilesSuffix(distOrRoot);
            }

            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static string? InferSteamAppId(string rootPath)
    {
        string? parent = Path.GetDirectoryName(rootPath);
        if (string.IsNullOrEmpty(parent))
        {
            return null;
        }

        if (!string.Equals(Path.GetFileName(parent), "compatdata", StringComparison.Ordinal))
        {
            return null;
        }

        string candidate = Path.GetFileName(rootPath);
        return candidate.Length > 0 && candidate.All(char.IsDigit) ? candidate : null;
    }

    public static ProtonPrefixInfo Inspect(string path)
    {
        ProtonPrefixLayout layout = DetectLayout(path);
        bool isValid = ValidateLayout(layout, out string? validationError);
        bool isInitialized = isValid && IsInitialized(layout);
        PrefixArchitecture arch = isInitialized || File.Exists(layout.SystemRegistryPath)
            ? ReadArchitecture(layout.SystemRegistryPath)
            : PrefixArchitecture.Unknown;

        string? protonVersion = ReadProtonVersion(layout.VersionFilePath);
        string? protonPath = ReadConfiguredProtonPath(layout.ConfigInfoPath);
        string? steamAppId = InferSteamAppId(layout.RootPath);
        IReadOnlyList<int> activePids = Directory.Exists(layout.RootPath)
            ? LinuxNative.GetActiveProcessIdsForPrefix(layout.RootPath, layout.WinePrefixPath)
            : [];

        DateTimeOffset? createdUtc = null;
        DateTimeOffset? modifiedUtc = null;
        if (Directory.Exists(layout.RootPath))
        {
            var dirInfo = new DirectoryInfo(layout.RootPath);
            createdUtc = new DateTimeOffset(dirInfo.CreationTimeUtc, TimeSpan.Zero);
            modifiedUtc = new DateTimeOffset(dirInfo.LastWriteTimeUtc, TimeSpan.Zero);
        }

        string name = Path.GetFileName(layout.RootPath);
        if (string.IsNullOrEmpty(name))
        {
            name = layout.RootPath;
        }

        return new ProtonPrefixInfo
        {
            Name = name,
            RootPath = layout.RootPath,
            WinePrefixPath = layout.WinePrefixPath,
            LayoutKind = layout.LayoutKind,
            IsValid = isValid,
            ValidationError = validationError,
            IsInitialized = isInitialized,
            Architecture = arch,
            ProtonVersion = protonVersion,
            ConfiguredProtonPath = protonPath,
            SteamAppId = steamAppId,
            HasActiveProcesses = activePids.Count > 0,
            ActiveProcessIds = activePids,
            CreatedAtUtc = createdUtc,
            LastModifiedUtc = modifiedUtc,
            Layout = layout
        };
    }

    private static ProtonPrefixLayout BuildLayout(PrefixLayoutKind kind, string rootPath, string winePrefixPath)
    {
        return new ProtonPrefixLayout(
            LayoutKind: kind,
            RootPath: rootPath,
            WinePrefixPath: winePrefixPath,
            DriveCPath: Path.Combine(winePrefixPath, "drive_c"),
            DosDevicesPath: Path.Combine(winePrefixPath, "dosdevices"),
            UsersPath: Path.Combine(winePrefixPath, "drive_c", "users"),
            SystemRegistryPath: Path.Combine(winePrefixPath, "system.reg"),
            UserRegistryPath: Path.Combine(winePrefixPath, "user.reg"),
            UserDefRegistryPath: Path.Combine(winePrefixPath, "userdef.reg"),
            Kernel32Path: Path.Combine(winePrefixPath, "drive_c", "windows", "system32", "kernel32.dll"),
            VersionFilePath: Path.Combine(rootPath, "version"),
            ConfigInfoPath: Path.Combine(rootPath, "config_info"),
            TrackedFilesPath: Path.Combine(rootPath, "tracked_files"),
            CreationSyncGuardPath: Path.Combine(winePrefixPath, "creation_sync_guard"),
            LockFilePath: Path.Combine(rootPath, "pfx.lock"),
            ShaderCachePath: Path.Combine(rootPath, "shadercache"));
    }

    private static bool HasProtonMetadataFiles(string directory)
    {
        if (File.Exists(Path.Combine(directory, "version")) ||
            File.Exists(Path.Combine(directory, "config_info")) ||
            File.Exists(Path.Combine(directory, "tracked_files")) ||
            File.Exists(Path.Combine(directory, "pfx.lock")) ||
            Directory.Exists(Path.Combine(directory, "shadercache")))
        {
            return true;
        }

        string? parent = Path.GetDirectoryName(directory);
        return !string.IsNullOrEmpty(parent) &&
               string.Equals(Path.GetFileName(parent), "compatdata", StringComparison.Ordinal);
    }

    private static bool IsSymlinkPointingToParent(string pfxPath, string parentPath)
    {
        try
        {
            var info = new DirectoryInfo(pfxPath);
            if (info.LinkTarget is null)
            {
                return false;
            }

            string resolvedTarget = LinuxNative.ResolvePathFollowingSymlinks(pfxPath);
            string resolvedParent = LinuxNative.ResolvePathFollowingSymlinks(parentPath);
            return string.Equals(resolvedTarget, resolvedParent, StringComparison.Ordinal);
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static string StripDistOrFilesSuffix(string path)
    {
        if (path.EndsWith("/files", StringComparison.Ordinal))
        {
            return path[..^"/files".Length];
        }

        if (path.EndsWith("/dist", StringComparison.Ordinal))
        {
            return path[..^"/dist".Length];
        }

        return path;
    }

    private static bool IsPathInsideOrEqual(string candidate, string root)
    {
        if (string.Equals(candidate, root, StringComparison.Ordinal))
        {
            return true;
        }

        string prefix = root.EndsWith('/') ? root : root + "/";
        return candidate.StartsWith(prefix, StringComparison.Ordinal);
    }
}
