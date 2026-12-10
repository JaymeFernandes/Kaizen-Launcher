// Why: Implements IProtonDiscovery as the public entry point coordinating Steam, runtime, UMU, and Proton scanners.

using Kaizen.ProtonPrefixes.Domain.Abstractions;
using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Exceptions;
using Kaizen.ProtonPrefixes.Domain.Models;

namespace Kaizen.ProtonPrefixes.Infrastructure.Discovery;

/// <summary>
/// Discovers and validates Steam installations, Steam Linux Runtimes, UMU launchers, and Proton compatibility tools on Linux.
/// </summary>
public sealed class ProtonDiscovery : IProtonDiscovery
{
    /// <summary>
    /// Discovers Steam installations present on the Linux host (including traditional and Flatpak Steam).
    /// </summary>
    /// <param name="additionalSteamPaths">Optional extra Steam root directories to probe.</param>
    /// <returns>A read-only list of discovered Steam installations ordered by preference.</returns>
    public IReadOnlyList<SteamInstallation> DiscoverSteamInstallations(
        IEnumerable<string>? additionalSteamPaths = null)
    {
        return SteamInstallationScanner.DiscoverSteamInstallations(additionalSteamPaths);
    }

    /// <summary>
    /// Discovers all valid Proton installations across Steam libraries, <c>compatibilitytools.d</c>, UMU, and custom paths.
    /// </summary>
    /// <param name="additionalSearchPaths">Optional directories containing Proton folders (or a Proton folder directly).</param>
    /// <param name="additionalSteamPaths">Optional extra Steam root directories to inspect.</param>
    /// <returns>A read-only list of validated <see cref="ProtonInstallation"/> records.</returns>
    public IReadOnlyList<ProtonInstallation> DiscoverProtonInstallations(
        IEnumerable<string>? additionalSearchPaths = null,
        IEnumerable<string>? additionalSteamPaths = null)
    {
        IReadOnlyList<SteamInstallation> steamInstallations = DiscoverSteamInstallations(additionalSteamPaths);
        return ProtonBuildScanner.DiscoverProtonInstallations(steamInstallations, additionalSearchPaths);
    }

    /// <summary>
    /// Validates and inspects a Proton installation at the specified directory path.
    /// </summary>
    /// <param name="protonPath">Path to the Proton directory.</param>
    /// <returns>The inspected <see cref="ProtonInstallation"/>.</returns>
    /// <exception cref="ProtonInstallationException">Thrown when the path is not a valid Proton installation.</exception>
    public ProtonInstallation InspectInstallation(string protonPath)
    {
        if (string.IsNullOrWhiteSpace(protonPath))
        {
            throw new ProtonInstallationException("Proton path cannot be null or empty.", protonPath);
        }

        if (!ProtonBuildScanner.TryInspectInstallation(protonPath, out ProtonInstallation? installation, isSteamCommon: false) ||
            installation is null)
        {
            throw new ProtonInstallationException(
                $"The directory '{protonPath}' is not a valid Proton compatibility tool installation.",
                protonPath);
        }

        return installation;
    }

    /// <summary>
    /// Attempts to validate and inspect a Proton installation directory.
    /// </summary>
    /// <param name="protonPath">Path to the candidate Proton directory.</param>
    /// <param name="installation">When this method returns <see langword="true"/>, contains the inspected installation.</param>
    /// <returns><see langword="true"/> if the directory is a valid Proton installation; otherwise <see langword="false"/>.</returns>
    public bool TryInspectInstallation(string protonPath, out ProtonInstallation? installation)
    {
        return ProtonBuildScanner.TryInspectInstallation(protonPath, out installation, isSteamCommon: false);
    }

    /// <summary>
    /// Finds a Steam Linux Runtime installation matching the requested <see cref="SteamLinuxRuntimeKind"/>.
    /// </summary>
    /// <param name="kind">The runtime kind to locate.</param>
    /// <param name="additionalSteamPaths">Optional extra Steam root paths to search.</param>
    /// <returns>The matching <see cref="SteamRuntimeInstallation"/>, or <see langword="null"/> if not found.</returns>
    public SteamRuntimeInstallation? FindRuntime(
        SteamLinuxRuntimeKind kind,
        IEnumerable<string>? additionalSteamPaths = null)
    {
        return SteamInstallationScanner.FindRuntime(kind, additionalSteamPaths);
    }

    /// <summary>
    /// Discovers the <c>umu-run</c> executable on the system, if installed.
    /// </summary>
    /// <param name="explicitPath">Optional explicit path to check first.</param>
    /// <returns>The resolved path to <c>umu-run</c>, or <see langword="null"/> if not found.</returns>
    public string? DiscoverUmuLauncher(string? explicitPath = null)
    {
        return ProtonBuildScanner.DiscoverUmuLauncher(explicitPath);
    }
}
