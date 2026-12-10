// Why: Abstracts prefix layout detection, structural validation, and metadata inspection behind a testable contract.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;

namespace Kaizen.ProtonPrefixes.Domain.Abstractions;

/// <summary>
/// Provides layout detection, validation, and metadata inspection for Proton and Wine prefixes.
/// </summary>
public interface IPrefixInspector
{
    /// <summary>
    /// Detects the filesystem layout of the prefix at <paramref name="path"/>.
    /// </summary>
    /// <param name="path">Root or <c>pfx</c> directory path.</param>
    /// <returns>The resolved <see cref="ProtonPrefixLayout"/>.</returns>
    ProtonPrefixLayout DetectLayout(string path);

    /// <summary>
    /// Validates whether the detected layout is structurally sound and free of symlink escapes.
    /// </summary>
    /// <param name="layout">The layout to validate.</param>
    /// <param name="error">When returning <see langword="false"/>, contains the failure reason.</param>
    /// <returns><see langword="true"/> if valid; otherwise <see langword="false"/>.</returns>
    bool ValidateLayout(ProtonPrefixLayout layout, out string? error);

    /// <summary>
    /// Checks whether the prefix has been initialized with registry hives, <c>kernel32.dll</c>, and <c>dosdevices/c:</c>.
    /// </summary>
    /// <param name="layout">The prefix layout to inspect.</param>
    /// <returns><see langword="true"/> if initialized; otherwise <see langword="false"/>.</returns>
    bool IsInitialized(ProtonPrefixLayout layout);

    /// <summary>
    /// Reads the configured Windows architecture from <c>system.reg</c>.
    /// </summary>
    /// <param name="systemRegistryPath">Path to <c>system.reg</c>.</param>
    /// <returns>The detected <see cref="PrefixArchitecture"/>.</returns>
    PrefixArchitecture ReadArchitecture(string systemRegistryPath);

    /// <summary>
    /// Reads the Proton installation path recorded in <c>config_info</c>, if available.
    /// </summary>
    /// <param name="configInfoPath">Path to <c>config_info</c>.</param>
    /// <returns>The Proton root path, or <see langword="null"/> if not found.</returns>
    string? ReadConfiguredProtonPath(string configInfoPath);

    /// <summary>
    /// Performs a complete inspection of the prefix at <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The prefix path to inspect.</param>
    /// <returns>A populated <see cref="ProtonPrefixInfo"/> snapshot.</returns>
    ProtonPrefixInfo Inspect(string path);
}
