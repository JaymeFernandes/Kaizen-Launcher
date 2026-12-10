// Why: Holds global manager defaults (prefix root, custom search paths, default backend) decoupled from execution logic.

using Kaizen.ProtonPrefixes.Domain.Enums;

namespace Kaizen.ProtonPrefixes.Domain.Options;

/// <summary>
/// Configuration options for managing Proton prefixes.
/// </summary>
public sealed record ProtonPrefixManagerOptions
{
    /// <summary>
    /// Gets the root directory where managed prefixes are stored.
    /// Defaults to <c>$XDG_DATA_HOME/kaizen/prefixes</c> (or <c>~/.local/share/kaizen/prefixes</c>).
    /// </summary>
    public string? PrefixesRootPath { get; init; }

    /// <summary>
    /// Gets additional directories scanned when discovering Proton installations.
    /// </summary>
    public IReadOnlyList<string> AdditionalProtonSearchPaths { get; init; } = [];

    /// <summary>
    /// Gets additional Steam root directories to scan alongside standard Linux and Flatpak Steam paths.
    /// </summary>
    public IReadOnlyList<string> AdditionalSteamPaths { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether prefix listing should also include Steam <c>compatdata</c> prefixes.
    /// </summary>
    public bool IncludeSteamCompatDataInListing { get; init; }

    /// <summary>
    /// Gets an explicit path to the <c>umu-run</c> executable.
    /// </summary>
    public string? UmuLauncherPath { get; init; }

    /// <summary>
    /// Gets the default execution backend used for Proton invocations.
    /// </summary>
    public ProtonExecutionBackend DefaultExecutionBackend { get; init; } = ProtonExecutionBackend.Auto;

    /// <summary>
    /// Gets whether Steam Linux Runtimes should be used automatically when required by a Proton installation.
    /// </summary>
    public bool UseSteamRuntimeIfAvailable { get; init; } = true;
}
