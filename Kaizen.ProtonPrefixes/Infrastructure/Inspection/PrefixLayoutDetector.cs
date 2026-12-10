// Why: Detects whether a directory follows Proton compatdata, UMU symlinked, or traditional Wine layouts.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;

namespace Kaizen.ProtonPrefixes.Infrastructure.Inspection;

/// <summary>
/// Resolves filesystem paths and layout classification for a prefix root or <c>pfx</c> directory.
/// </summary>
internal static class PrefixLayoutDetector
{
    public static ProtonPrefixLayout Detect(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string normalized = LinuxPathUtilities.TrimTrailingSeparator(
            Path.GetFullPath(LinuxPathUtilities.ExpandUserHome(path)));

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
                if (HasProtonMetadataFiles(parent) || IsSymlinkPointingToParent(normalized, parent))
                {
                    return Detect(parent);
                }
            }
        }

        string pfxCandidate = Path.Combine(normalized, "pfx");
        if (Directory.Exists(pfxCandidate))
        {
            var pfxInfo = new DirectoryInfo(pfxCandidate);
            if (pfxInfo.LinkTarget is not null)
            {
                string resolvedTarget = LinuxPathUtilities.ResolvePathFollowingSymlinks(pfxCandidate);
                string resolvedRoot = LinuxPathUtilities.ResolvePathFollowingSymlinks(normalized);
                if (string.Equals(resolvedTarget, resolvedRoot, StringComparison.Ordinal))
                {
                    return BuildLayout(PrefixLayoutKind.SymlinkedProton, normalized, normalized);
                }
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

            string resolvedTarget = LinuxPathUtilities.ResolvePathFollowingSymlinks(pfxPath);
            string resolvedParent = LinuxPathUtilities.ResolvePathFollowingSymlinks(parentPath);
            return string.Equals(resolvedTarget, resolvedParent, StringComparison.Ordinal);
        }
        catch (IOException)
        {
            return false;
        }
    }
}
