// Why: Protects prefixes from destructive operations while OS processes are still holding WINEPREFIX handles.

namespace Kaizen.ProtonPrefixes.Domain.Exceptions;

/// <summary>
/// Exception thrown when a destructive operation is attempted on a prefix that currently has active processes.
/// </summary>
public sealed class PrefixInUseException : ProtonPrefixException
{
    /// <summary>
    /// Gets the prefix root path that is currently in use.
    /// </summary>
    public string PrefixPath { get; }

    /// <summary>
    /// Gets the process identifiers currently referencing the prefix.
    /// </summary>
    public IReadOnlyList<int> ActiveProcessIds { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="PrefixInUseException"/> class.
    /// </summary>
    /// <param name="prefixPath">The prefix path in use.</param>
    /// <param name="activeProcessIds">The active PIDs associated with the prefix.</param>
    public PrefixInUseException(string prefixPath, IReadOnlyList<int> activeProcessIds)
        : base($"The prefix '{prefixPath}' is currently in use by {activeProcessIds.Count} process(es).")
    {
        PrefixPath = prefixPath;
        ActiveProcessIds = activeProcessIds;
    }
}
