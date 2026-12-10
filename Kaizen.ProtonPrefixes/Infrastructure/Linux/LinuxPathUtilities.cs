// Why: Centralizes Linux path expansion (tilde, XDG directories, Flatpak host overrides, and symlink resolution).

namespace Kaizen.ProtonPrefixes.Infrastructure.Linux;

/// <summary>
/// Provides Linux-aware path normalization, XDG directory resolution, and symlink resolution helpers.
/// </summary>
internal static class LinuxPathUtilities
{
    /// <summary>
    /// Gets the current user's home directory from <c>HOME</c> or the OS user profile.
    /// </summary>
    public static string GetUserHomeDirectory()
    {
        string? home = Environment.GetEnvironmentVariable("HOME");
        if (!string.IsNullOrWhiteSpace(home))
        {
            return Path.GetFullPath(home);
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    /// <summary>
    /// Resolves <c>XDG_DATA_HOME</c> (preferring <c>HOST_XDG_DATA_HOME</c> inside Flatpak when requested).
    /// </summary>
    public static string GetXdgDataHome(bool preferHostInFlatpak = false)
    {
        if (preferHostInFlatpak &&
            string.Equals(Environment.GetEnvironmentVariable("container"), "flatpak", StringComparison.Ordinal))
        {
            string? hostDataHome = Environment.GetEnvironmentVariable("HOST_XDG_DATA_HOME");
            if (!string.IsNullOrWhiteSpace(hostDataHome))
            {
                return Path.GetFullPath(ExpandUserHome(hostDataHome));
            }
        }

        string? xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (!string.IsNullOrWhiteSpace(xdgDataHome))
        {
            return Path.GetFullPath(ExpandUserHome(xdgDataHome));
        }

        return Path.Combine(GetUserHomeDirectory(), ".local", "share");
    }

    /// <summary>
    /// Expands leading <c>~</c> or <c>~/</c> segments using <see cref="GetUserHomeDirectory"/>.
    /// </summary>
    public static string ExpandUserHome(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        if (path == "~")
        {
            return GetUserHomeDirectory();
        }

        if (path.StartsWith("~/", StringComparison.Ordinal))
        {
            return Path.Combine(GetUserHomeDirectory(), path[2..]);
        }

        return path;
    }

    /// <summary>
    /// Resolves a file or directory path to its real canonical path by following symbolic links and symlinked ancestors.
    /// </summary>
    public static string ResolvePathFollowingSymlinks(string path)
    {
        string full = Path.GetFullPath(ExpandUserHome(path));
        if (!OperatingSystem.IsLinux())
        {
            return full;
        }

        try
        {
            var dirInfo = new DirectoryInfo(full);
            if (dirInfo.Exists)
            {
                FileSystemInfo? target = dirInfo.ResolveLinkTarget(returnFinalTarget: true);
                if (target is not null)
                {
                    return TrimTrailingSeparator(Path.GetFullPath(target.FullName));
                }

                // Also resolve parent symlinks if any ancestor is a symlink.
                string? realPath = ResolveAncestors(full);
                if (realPath is not null)
                {
                    return TrimTrailingSeparator(realPath);
                }
            }
            else if (File.Exists(full))
            {
                var fileInfo = new FileInfo(full);
                FileSystemInfo? target = fileInfo.ResolveLinkTarget(returnFinalTarget: true);
                if (target is not null)
                {
                    return Path.GetFullPath(target.FullName);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return TrimTrailingSeparator(full);
    }

    /// <summary>
    /// Removes trailing directory separators while preserving the root path <c>/</c>.
    /// </summary>
    public static string TrimTrailingSeparator(string path)
    {
        if (path.Length <= 1)
        {
            return path;
        }

        return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static string? ResolveAncestors(string fullPath)
    {
        string trimmed = TrimTrailingSeparator(fullPath);
        if (trimmed == "/")
        {
            return "/";
        }

        var parts = new Stack<string>();
        string? current = trimmed;
        while (!string.IsNullOrEmpty(current) && current != "/")
        {
            try
            {
                if (Directory.Exists(current))
                {
                    var info = new DirectoryInfo(current);
                    FileSystemInfo? target = info.ResolveLinkTarget(returnFinalTarget: true);
                    if (target is not null)
                    {
                        string resolvedBase = TrimTrailingSeparator(Path.GetFullPath(target.FullName));
                        while (parts.Count > 0)
                        {
                            resolvedBase = Path.Combine(resolvedBase, parts.Pop());
                        }

                        return resolvedBase;
                    }
                }
            }
            catch (IOException)
            {
                break;
            }

            parts.Push(Path.GetFileName(current));
            current = Path.GetDirectoryName(current);
        }

        return trimmed;
    }
}
