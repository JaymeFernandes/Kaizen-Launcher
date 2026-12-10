// Why: Abstracts Steam, runtime, UMU, and Proton discovery so Core can be tested without scanning the host filesystem.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;

namespace Kaizen.ProtonPrefixes.Domain.Abstractions;

/// <summary>
/// Discovers and validates Steam installations, Steam Linux Runtimes, UMU launchers, and Proton builds.
/// </summary>
public interface IProtonDiscovery
{
    /// <summary>
    /// Discovers Steam installations present on the Linux host (including traditional and Flatpak Steam).
    /// </summary>
    /// <param name="additionalSteamPaths">Optional extra Steam root directories to probe.</param>
    /// <returns>A read-only list of discovered Steam installations ordered by preference.</returns>
    IReadOnlyList<SteamInstallation> DiscoverSteamInstallations(IEnumerable<string>? additionalSteamPaths = null);

    /// <summary>
    /// Discovers all valid Proton installations across Steam libraries, <c>compatibilitytools.d</c>, UMU, and custom paths.
    /// </summary>
    /// <param name="additionalSearchPaths">Optional directories containing Proton folders (or a Proton folder directly).</param>
    /// <param name="additionalSteamPaths">Optional extra Steam root directories to inspect.</param>
    /// <returns>A read-only list of validated <see cref="ProtonInstallation"/> records.</returns>
    IReadOnlyList<ProtonInstallation> DiscoverProtonInstallations(
        IEnumerable<string>? additionalSearchPaths = null,
        IEnumerable<string>? additionalSteamPaths = null);

    /// <summary>
    /// Validates and inspects a Proton installation at the specified directory path.
    /// </summary>
    /// <param name="protonPath">Path to the Proton directory.</param>
    /// <returns>The inspected <see cref="ProtonInstallation"/>.</returns>
    ProtonInstallation InspectInstallation(string protonPath);

    /// <summary>
    /// Attempts to validate and inspect a Proton installation directory.
    /// </summary>
    /// <param name="protonPath">Path to the candidate Proton directory.</param>
    /// <param name="installation">When this method returns <see langword="true"/>, contains the inspected installation.</param>
    /// <returns><see langword="true"/> if the directory is a valid Proton installation; otherwise <see langword="false"/>.</returns>
    bool TryInspectInstallation(string protonPath, out ProtonInstallation? installation);

    /// <summary>
    /// Finds a Steam Linux Runtime installation matching the requested <see cref="SteamLinuxRuntimeKind"/>.
    /// </summary>
    /// <param name="kind">The runtime kind to locate.</param>
    /// <param name="additionalSteamPaths">Optional extra Steam root paths to search.</param>
    /// <returns>The matching <see cref="SteamRuntimeInstallation"/>, or <see langword="null"/> if not found.</returns>
    SteamRuntimeInstallation? FindRuntime(
        SteamLinuxRuntimeKind kind,
        IEnumerable<string>? additionalSteamPaths = null);

    /// <summary>
    /// Discovers the <c>umu-run</c> executable on the system, if installed.
    /// </summary>
    /// <param name="explicitPath">Optional explicit path to check first.</param>
    /// <returns>The resolved path to <c>umu-run</c>, or <see langword="null"/> if not found.</returns>
    string? DiscoverUmuLauncher(string? explicitPath = null);
}
