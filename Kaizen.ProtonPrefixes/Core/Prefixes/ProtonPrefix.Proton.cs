// Why: Manages resolving and upgrading the Proton installation associated with a ProtonPrefix.

using Kaizen.ProtonPrefixes.Domain.Exceptions;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Domain.Options;

namespace Kaizen.ProtonPrefixes.Core.Prefixes;

public partial class ProtonPrefix
{
    /// <summary>
    /// Changes the Proton installation used by this prefix, optionally upgrading an already-initialized prefix.
    /// </summary>
    /// <param name="newProton">The target <see cref="ProtonInstallation"/>.</param>
    /// <param name="upgradeIfInitialized">When <see langword="true"/> and the prefix is already initialized, runs Proton initialization/upgrade with the new version.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    public async Task ChangeProtonAsync(
        ProtonInstallation newProton,
        bool upgradeIfInitialized = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(newProton);

        if (HasActiveProcesses())
        {
            await StopProcessesAsync(force: false, cancellationToken).ConfigureAwait(false);
        }

        Proton = newProton;

        if (upgradeIfInitialized && IsInitialized())
        {
            await InitializeAsync(
                new PrefixInitializeOptions
                {
                    Proton = newProton,
                    ExecutionBackend = _managerOptions.DefaultExecutionBackend,
                    UseSteamRuntimeIfAvailable = _managerOptions.UseSteamRuntimeIfAvailable
                },
                cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Changes the Proton installation used by this prefix by path, optionally upgrading an already-initialized prefix.
    /// </summary>
    /// <param name="newProtonPath">Path to the new Proton installation directory.</param>
    /// <param name="upgradeIfInitialized">When <see langword="true"/> and the prefix is already initialized, runs Proton initialization/upgrade with the new version.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    public Task ChangeProtonAsync(
        string newProtonPath,
        bool upgradeIfInitialized = true,
        CancellationToken cancellationToken = default)
    {
        ProtonInstallation inspected = _discovery.InspectInstallation(newProtonPath);
        return ChangeProtonAsync(inspected, upgradeIfInitialized, cancellationToken);
    }

    private ProtonInstallation ResolveProtonForOperation(ProtonInstallation? explicitProton, string? explicitPath)
    {
        if (explicitProton is not null)
        {
            return explicitProton;
        }

        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return _discovery.InspectInstallation(explicitPath);
        }

        if (Proton is not null)
        {
            return Proton;
        }

        ProtonInstallation? resolved = TryResolveConfiguredProton(Layout);
        if (resolved is not null)
        {
            return resolved;
        }

        throw new ProtonInstallationException(
            $"No Proton installation is associated with prefix '{RootPath}'. Provide a valid Proton installation.");
    }

    private ProtonInstallation? TryResolveConfiguredProton(ProtonPrefixLayout layout)
    {
        string? configuredPath = _inspector.ReadConfiguredProtonPath(layout.ConfigInfoPath);
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return null;
        }

        return _discovery.TryInspectInstallation(configuredPath, out ProtonInstallation? installation)
            ? installation
            : null;
    }
}
