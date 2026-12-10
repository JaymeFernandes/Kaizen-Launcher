// Why: Exposes a read-only snapshot of a prefix's health, metadata, architecture, and active OS processes.

using Kaizen.ProtonPrefixes.Domain.Enums;

namespace Kaizen.ProtonPrefixes.Domain.Models;

/// <summary>
/// Contains detailed inspection metadata for a Proton or Wine prefix.
/// </summary>
public sealed record ProtonPrefixInfo
{
    /// <summary>
    /// Gets the prefix name (directory name of <see cref="RootPath"/>).
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the resolved root path of the prefix.
    /// </summary>
    public required string RootPath { get; init; }

    /// <summary>
    /// Gets the resolved Wine prefix path (<c>pfx/</c> or <see cref="RootPath"/>).
    /// </summary>
    public required string WinePrefixPath { get; init; }

    /// <summary>
    /// Gets the detected prefix layout kind.
    /// </summary>
    public PrefixLayoutKind LayoutKind { get; init; }

    /// <summary>
    /// Gets a value indicating whether the prefix directory structure is structurally valid.
    /// </summary>
    public bool IsValid { get; init; }

    /// <summary>
    /// Gets the reason validation failed, or <see langword="null"/> when valid.
    /// </summary>
    public string? ValidationError { get; init; }

    /// <summary>
    /// Gets a value indicating whether the prefix has already been initialized.
    /// </summary>
    public bool IsInitialized { get; init; }

    /// <summary>
    /// Gets the Windows architecture detected from <c>system.reg</c>.
    /// </summary>
    public PrefixArchitecture Architecture { get; init; }

    /// <summary>
    /// Gets the Proton prefix version read from the <c>version</c> file, if present.
    /// </summary>
    public string? ProtonVersion { get; init; }

    /// <summary>
    /// Gets the Proton installation path extracted from <c>config_info</c>, if present.
    /// </summary>
    public string? ConfiguredProtonPath { get; init; }

    /// <summary>
    /// Gets the Steam AppID inferred when the prefix resides under a Steam <c>compatdata</c> directory, if applicable.
    /// </summary>
    public string? SteamAppId { get; init; }

    /// <summary>
    /// Gets a value indicating whether any live OS processes are currently using this prefix.
    /// </summary>
    public bool HasActiveProcesses { get; init; }

    /// <summary>
    /// Gets the PIDs of active processes referencing this prefix.
    /// </summary>
    public IReadOnlyList<int> ActiveProcessIds { get; init; } = [];

    /// <summary>
    /// Gets the directory creation timestamp in UTC, if available.
    /// </summary>
    public DateTimeOffset? CreatedAtUtc { get; init; }

    /// <summary>
    /// Gets the last modification timestamp of the prefix in UTC, if available.
    /// </summary>
    public DateTimeOffset? LastModifiedUtc { get; init; }

    /// <summary>
    /// Gets the complete resolved layout paths for this prefix.
    /// </summary>
    public required ProtonPrefixLayout Layout { get; init; }
}
