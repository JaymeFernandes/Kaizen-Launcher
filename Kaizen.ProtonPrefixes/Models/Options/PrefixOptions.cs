using Kaizen.ProtonPrefixes.Proton;

namespace Kaizen.ProtonPrefixes.Models.Options;

/// <summary>
/// Configuration options for creating a new Proton prefix.
/// </summary>
public sealed class PrefixOptions
{
    /// <summary>
    /// Gets or sets the logical name of the prefix (used as the directory name when <see cref="TargetPath"/> is not specified).
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets an explicit target directory path for the prefix. Overrides <see cref="ProtonPrefixManagerOptions.PrefixesRootPath"/>.
    /// </summary>
    public string? TargetPath { get; set; }

    /// <summary>
    /// Gets or sets the path to the Proton installation directory to associate with this prefix.
    /// </summary>
    public string? ProtonPath { get; set; }

    /// <summary>
    /// Gets or sets an already-inspected <see cref="ProtonInstallation"/> instance. Takes precedence over <see cref="ProtonPath"/>.
    /// </summary>
    public ProtonInstallation? Proton { get; set; }

    /// <summary>
    /// Gets or sets the desired Windows architecture for the prefix. Defaults to <see cref="PrefixArchitecture.Win64"/>.
    /// </summary>
    public PrefixArchitecture Architecture { get; set; } = PrefixArchitecture.Win64;

    /// <summary>
    /// Gets or sets a value indicating whether <see cref="ProtonPrefix.InitializeAsync"/> should be invoked immediately during creation.
    /// </summary>
    public bool Initialize { get; set; }

    /// <summary>
    /// Gets or sets initialization options used when <see cref="Initialize"/> is <see langword="true"/>.
    /// </summary>
    public PrefixInitializeOptions? InitializeOptions { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to enable the Linux <c>FS_CASEFOLD_FL</c> flag on the newly created <c>drive_c</c> directory when supported.
    /// </summary>
    public bool EnableCasefold { get; set; } = true;
}
