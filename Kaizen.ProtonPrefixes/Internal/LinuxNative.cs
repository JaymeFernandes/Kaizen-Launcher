using System.Runtime.InteropServices;

namespace Kaizen.ProtonPrefixes.Internal;

internal static partial class LinuxNative
{
    private const int O_RDONLY = 0;
    private const int O_DIRECTORY = 0x10000;
    private const int O_CLOEXEC = 0x80000;
    private const ulong FS_IOC_GETFLAGS = 0x80086601;
    private const ulong FS_IOC_SETFLAGS = 0x40086602;
    private const uint FS_CASEFOLD_FL = 0x40000000;

    public const int SIGTERM = 15;
    public const int SIGKILL = 9;

    [LibraryImport("libc", EntryPoint = "open", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int Open(string pathname, int flags);

    [LibraryImport("libc", EntryPoint = "close", SetLastError = true)]
    private static partial int Close(int fd);

    [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    private static partial int Ioctl(int fd, nuint request, ref uint argp);

    [LibraryImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static partial int Kill(int pid, int sig);

    public static bool TryEnableCasefold(string directoryPath)
    {
        if (!OperatingSystem.IsLinux() || string.IsNullOrWhiteSpace(directoryPath))
        {
            return false;
        }

        if (!Directory.Exists(directoryPath))
        {
            return false;
        }

        try
        {
            using var enumerator = Directory.EnumerateFileSystemEntries(directoryPath).GetEnumerator();
            if (enumerator.MoveNext())
            {
                return false;
            }
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }

        int fd = Open(directoryPath, O_RDONLY | O_DIRECTORY | O_CLOEXEC);
        if (fd < 0)
        {
            return false;
        }

        try
        {
            uint flags = 0;
            if (Ioctl(fd, (nuint)FS_IOC_GETFLAGS, ref flags) != 0)
            {
                return false;
            }

            if ((flags & FS_CASEFOLD_FL) != 0)
            {
                return true;
            }

            flags |= FS_CASEFOLD_FL;
            return Ioctl(fd, (nuint)FS_IOC_SETFLAGS, ref flags) == 0;
        }
        finally
        {
            _ = Close(fd);
        }
    }

    public static bool TrySendSignal(int pid, int signal)
    {
        if (!OperatingSystem.IsLinux() || pid <= 0)
        {
            return false;
        }

        return Kill(pid, signal) == 0;
    }

    public static IReadOnlyList<int> GetActiveProcessIdsForPrefix(string rootPath, string winePrefixPath)
    {
        if (!OperatingSystem.IsLinux() || !Directory.Exists("/proc"))
        {
            return [];
        }

        var targets = new HashSet<string>(StringComparer.Ordinal);
        AddNormalizedTarget(targets, rootPath);
        AddNormalizedTarget(targets, winePrefixPath);

        if (targets.Count == 0)
        {
            return [];
        }

        var activePids = new List<int>();
        IEnumerable<string> procEntries;
        try
        {
            procEntries = Directory.EnumerateDirectories("/proc");
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }

        foreach (string entry in procEntries)
        {
            string pidText = Path.GetFileName(entry);
            if (!int.TryParse(pidText, out int pid) || pid <= 0)
            {
                continue;
            }

            string environPath = Path.Combine(entry, "environ");
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(environPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (bytes.Length == 0)
            {
                continue;
            }

            string envText = System.Text.Encoding.UTF8.GetString(bytes);
            ReadOnlySpan<char> span = envText.AsSpan();
            while (!span.IsEmpty)
            {
                int nullIdx = span.IndexOf('\0');
                ReadOnlySpan<char> variable = nullIdx >= 0 ? span[..nullIdx] : span;
                span = nullIdx >= 0 ? span[(nullIdx + 1)..] : ReadOnlySpan<char>.Empty;

                if (variable.IsEmpty)
                {
                    continue;
                }

                int eqIdx = variable.IndexOf('=');
                if (eqIdx <= 0)
                {
                    continue;
                }

                ReadOnlySpan<char> name = variable[..eqIdx];
                if (!name.Equals("WINEPREFIX", StringComparison.Ordinal) &&
                    !name.Equals("STEAM_COMPAT_DATA_PATH", StringComparison.Ordinal))
                {
                    continue;
                }

                string value = variable[(eqIdx + 1)..].ToString();
                if (string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                string normalizedValue = NormalizeForComparison(value);
                if (targets.Contains(normalizedValue))
                {
                    activePids.Add(pid);
                    break;
                }
            }
        }

        return activePids;
    }

    public static IReadOnlyList<int> GetDescendantProcessIds(int rootPid)
    {
        if (!OperatingSystem.IsLinux() || rootPid <= 0 || !Directory.Exists("/proc"))
        {
            return [];
        }

        var parentByPid = new Dictionary<int, int>();
        try
        {
            foreach (string entry in Directory.EnumerateDirectories("/proc"))
            {
                string pidText = Path.GetFileName(entry);
                if (!int.TryParse(pidText, out int pid) || pid <= 0)
                {
                    continue;
                }

                string statPath = Path.Combine(entry, "stat");
                string statText;
                try
                {
                    statText = File.ReadAllText(statPath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                int closeParen = statText.LastIndexOf(')');
                if (closeParen < 0 || closeParen + 2 >= statText.Length)
                {
                    continue;
                }

                // Fields after ") ": state ppid ...
                string[] parts = statText[(closeParen + 2)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && int.TryParse(parts[1], out int ppid))
                {
                    parentByPid[pid] = ppid;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        var childrenByParent = new Dictionary<int, List<int>>();
        foreach (KeyValuePair<int, int> pair in parentByPid)
        {
            if (!childrenByParent.TryGetValue(pair.Value, out List<int>? children))
            {
                children = [];
                childrenByParent[pair.Value] = children;
            }
            children.Add(pair.Key);
        }

        var result = new List<int>();
        var visited = new HashSet<int> { rootPid };
        var queue = new Queue<int>();
        queue.Enqueue(rootPid);

        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            if (!childrenByParent.TryGetValue(current, out List<int>? children))
            {
                continue;
            }

            foreach (int child in children)
            {
                if (visited.Add(child))
                {
                    result.Add(child);
                    queue.Enqueue(child);
                }
            }
        }

        return result;
    }

    public static string GetUserHomeDirectory()
    {
        string? home = Environment.GetEnvironmentVariable("HOME");
        if (!string.IsNullOrWhiteSpace(home))
        {
            return Path.GetFullPath(home);
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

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
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return TrimTrailingSeparator(full);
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

    public static string TrimTrailingSeparator(string path)
    {
        if (path.Length <= 1)
        {
            return path;
        }

        return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static void AddNormalizedTarget(HashSet<string> targets, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        targets.Add(TrimTrailingSeparator(Path.GetFullPath(ExpandUserHome(path))));
        targets.Add(ResolvePathFollowingSymlinks(path));
    }

    private static string NormalizeForComparison(string path)
    {
        return ResolvePathFollowingSymlinks(path);
    }
}
