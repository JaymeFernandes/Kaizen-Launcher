using Kaizen.ProtonPrefixes.Proton;

namespace Kaizen.ProtonPrefixes.Models.Options;

/// <summary>
/// Configuration options for <see cref="ProtonPrefixManager"/>.
/// </summary>
public sealed class ProtonPrefixManagerOptions
{
    /// <summary>
    /// Gets or sets the root directory where managed prefixes are stored.
    /// Defaults to <c>$XDG_DATA_HOME/kaizen/prefixes</c> (or <c>~/.local/share/kaizen/prefixes</c>).
    /// </summary>
    public string? PrefixesRootPath { get; set; }

    /// <summary>
    /// Gets or sets additional directories scanned when discovering Proton installations.
    /// </summary>
    public IReadOnlyList<string> AdditionalProtonSearchPaths { get; set; } = [];

    /// <summary>
    /// Gets or sets additional Steam root directories to scan alongside standard Linux and Flatpak Steam paths.
    /// </summary>
    public IReadOnlyList<string> AdditionalSteamPaths { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether <see cref="ProtonPrefixManager.GetPrefixesAsync"/> should also include Steam <c>compatdata</c> prefixes.
    /// </summary>
    public bool IncludeSteamCompatDataInListing { get; set; }

    /// <summary>
    /// Gets or sets an explicit path to the <c>umu-run</c> executable.
    /// </summary>
    public string? UmuLauncherPath { get; set; }

    /// <summary>
    /// Gets or sets the default execution backend used for Proton invocations.
    /// </summary>
    public ProtonExecutionBackend DefaultExecutionBackend { get; set; } = ProtonExecutionBackend.Auto;

    /// <summary>
    /// Gets or sets whether Steam Linux Runtimes should be used automatically when required by a Proton installation.
    /// </summary>
    public bool UseSteamRuntimeIfAvailable { get; set; } = true;
}
