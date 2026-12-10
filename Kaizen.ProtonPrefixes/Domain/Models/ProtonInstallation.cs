// Why: Models a validated Proton installation and its resolved Wine/runtime paths as an immutable domain record.

using Kaizen.ProtonPrefixes.Domain.Enums;

namespace Kaizen.ProtonPrefixes.Domain.Models;

/// <summary>
/// Represents a validated Proton compatibility tool installation.
/// </summary>
public sealed record ProtonInstallation
{
    /// <summary>
    /// Gets the directory name of the Proton installation.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the human-readable display name from <c>compatibilitytool.vdf</c> or the directory name.
    /// </summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// Gets the resolved absolute path to the Proton installation root directory.
    /// </summary>
    public required string RootPath { get; init; }

    /// <summary>
    /// Gets the path to the <c>proton</c> entry script.
    /// </summary>
    public required string ProtonExecutablePath { get; init; }

    /// <summary>
    /// Gets the Wine distribution directory (<c>files/</c>, <c>dist/</c>, or <see cref="RootPath"/>).
    /// </summary>
    public required string DistributionPath { get; init; }

    /// <summary>
    /// Gets the path to <c>bin/wine</c> inside <see cref="DistributionPath"/>, if present.
    /// </summary>
    public string? WineBinaryPath { get; init; }

    /// <summary>
    /// Gets the path to <c>bin/wine64</c> inside <see cref="DistributionPath"/>, if present.
    /// </summary>
    public string? Wine64BinaryPath { get; init; }

    /// <summary>
    /// Gets the path to <c>bin/wineserver</c> inside <see cref="DistributionPath"/>, if present.
    /// </summary>
    public string? WineserverBinaryPath { get; init; }

    /// <summary>
    /// Gets the path to <c>share/default_pfx</c> inside <see cref="DistributionPath"/>, if present.
    /// </summary>
    public string? DefaultPrefixPath { get; init; }

    /// <summary>
    /// Gets the version string read from Proton's <c>version</c> file, if available.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets the classified Proton flavor.
    /// </summary>
    public ProtonFlavor Flavor { get; init; }

    /// <summary>
    /// Gets the Steam Linux Runtime declared by <c>require_tool_appid</c> in <c>toolmanifest.vdf</c>.
    /// </summary>
    public SteamLinuxRuntimeKind RequiredRuntime { get; init; }

    /// <summary>
    /// Gets the raw <c>require_tool_appid</c> value from <c>toolmanifest.vdf</c>, if any.
    /// </summary>
    public string? RequiredToolAppId { get; init; }

    /// <summary>
    /// Gets the <c>commandline</c> entry from <c>toolmanifest.vdf</c>, if present.
    /// </summary>
    public string? CommandLineTemplate { get; init; }

    /// <summary>
    /// Gets the <c>compatmanager_layer_name</c> entry from <c>toolmanifest.vdf</c>, if present.
    /// </summary>
    public string? CompatManagerLayerName { get; init; }

    /// <summary>
    /// Gets a value indicating whether this Proton build ships 32-bit Unix Wine libraries (<c>i386-unix/ntdll.so</c>).
    /// </summary>
    public bool SupportsWin32 { get; init; }
}
