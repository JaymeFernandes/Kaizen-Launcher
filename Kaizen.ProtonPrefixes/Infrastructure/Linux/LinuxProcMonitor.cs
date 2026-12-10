// Why: Encapsulates Linux /proc filesystem traversal to detect prefix locks and orphaned process trees.

namespace Kaizen.ProtonPrefixes.Infrastructure.Linux;

/// <summary>
/// Inspects live Linux processes via <c>/proc</c> to find prefix users and descendant PIDs.
/// </summary>
internal static class LinuxProcMonitor
{
    /// <summary>
    /// Finds all running PIDs whose environment references <paramref name="rootPath"/> or <paramref name="winePrefixPath"/>.
    /// </summary>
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
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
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

            if (ProcessEnvironMatchesAnyTarget(Path.Combine(entry, "environ"), targets))
            {
                activePids.Add(pid);
            }
        }

        return activePids;
    }

    /// <summary>
    /// Performs a breadth-first traversal over <c>/proc/&lt;pid&gt;/stat</c> to collect all descendant PIDs of <paramref name="rootPid"/>.
    /// </summary>
    public static IReadOnlyList<int> GetDescendantProcessIds(int rootPid)
    {
        if (!OperatingSystem.IsLinux() || rootPid <= 0 || !Directory.Exists("/proc"))
        {
            return [];
        }

        Dictionary<int, int> parentByPid = ReadProcessParentMap();
        if (parentByPid.Count == 0)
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

    private static bool ProcessEnvironMatchesAnyTarget(string environPath, HashSet<string> targets)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(environPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        if (bytes.Length == 0)
        {
            return false;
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

            if (targets.Contains(LinuxPathUtilities.ResolvePathFollowingSymlinks(value)))
            {
                return true;
            }
        }

        return false;
    }

    private static Dictionary<int, int> ReadProcessParentMap()
    {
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

                string statText;
                try
                {
                    statText = File.ReadAllText(Path.Combine(entry, "stat"));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                // Process command names may contain spaces/parentheses, so locate the final ')'.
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

        return parentByPid;
    }

    private static void AddNormalizedTarget(HashSet<string> targets, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        targets.Add(LinuxPathUtilities.TrimTrailingSeparator(Path.GetFullPath(LinuxPathUtilities.ExpandUserHome(path))));
        targets.Add(LinuxPathUtilities.ResolvePathFollowingSymlinks(path));
    }
}
