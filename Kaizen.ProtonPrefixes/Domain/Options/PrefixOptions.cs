// Why: Defines immutable creation options for provisioning a new prefix directory and optional initial boot.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;

namespace Kaizen.ProtonPrefixes.Domain.Options;

/// <summary>
/// Configuration options for creating a new Proton prefix.
/// </summary>
public sealed record PrefixOptions
{
    /// <summary>
    /// Gets the logical name of the prefix (used as the directory name when <see cref="TargetPath"/> is not specified).
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets an explicit target directory path for the prefix. Overrides <see cref="ProtonPrefixManagerOptions.PrefixesRootPath"/>.
    /// </summary>
    public string? TargetPath { get; init; }

    /// <summary>
    /// Gets the path to the Proton installation directory to associate with this prefix.
    /// </summary>
    public string? ProtonPath { get; init; }

    /// <summary>
    /// Gets an already-inspected <see cref="ProtonInstallation"/> instance. Takes precedence over <see cref="ProtonPath"/>.
    /// </summary>
    public ProtonInstallation? Proton { get; init; }

    /// <summary>
    /// Gets the desired Windows architecture for the prefix. Defaults to <see cref="PrefixArchitecture.Win64"/>.
    /// </summary>
    public PrefixArchitecture Architecture { get; init; } = PrefixArchitecture.Win64;

    /// <summary>
    /// Gets a value indicating whether initialization should be invoked immediately during creation.
    /// </summary>
    public bool Initialize { get; init; }

    /// <summary>
    /// Gets initialization options used when <see cref="Initialize"/> is <see langword="true"/>.
    /// </summary>
    public PrefixInitializeOptions? InitializeOptions { get; init; }

    /// <summary>
    /// Gets a value indicating whether to enable the Linux <c>FS_CASEFOLD_FL</c> flag on the newly created <c>drive_c</c> directory when supported.
    /// </summary>
    public bool EnableCasefold { get; init; } = true;
}
