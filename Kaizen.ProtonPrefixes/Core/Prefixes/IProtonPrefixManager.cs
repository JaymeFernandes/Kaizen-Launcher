// Why: Exposes the primary Core service contract for discovering, creating, listing, and deleting prefixes.

using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Domain.Options;

namespace Kaizen.ProtonPrefixes.Core.Prefixes;

/// <summary>
/// Manages discovery, creation, inspection, and deletion of Proton prefixes on Linux.
/// </summary>
public interface IProtonPrefixManager
{
    /// <summary>
    /// Gets the resolved root directory where managed prefixes are stored.
    /// </summary>
    string PrefixesRootPath { get; }

    /// <summary>
    /// Discovers all available Proton installations on the system.
    /// </summary>
    /// <param name="additionalSearchPaths">Optional extra directories to scan for Proton builds.</param>
    IReadOnlyList<ProtonInstallation> DiscoverProtonInstallations(IEnumerable<string>? additionalSearchPaths = null);

    /// <summary>
    /// Discovers Steam installations (both traditional and Flatpak) on the system.
    /// </summary>
    IReadOnlyList<SteamInstallation> DiscoverSteamInstallations();

    /// <summary>
    /// Lists all valid prefixes found under <see cref="PrefixesRootPath"/> (and optionally Steam <c>compatdata</c>).
    /// </summary>
    /// <param name="cancellationToken">Token to cancel enumeration.</param>
    Task<IReadOnlyList<ProtonPrefix>> GetPrefixesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets an existing prefix by name (under <see cref="PrefixesRootPath"/>) or by path.
    /// </summary>
    /// <param name="nameOrPath">The prefix directory name or filesystem path.</param>
    /// <param name="cancellationToken">Token to cancel inspection.</param>
    Task<ProtonPrefix?> GetPrefixAsync(string nameOrPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inspects any directory path as a Proton or Wine prefix and returns detailed status metadata.
    /// </summary>
    /// <param name="path">Path to inspect.</param>
    /// <param name="cancellationToken">Token to cancel inspection.</param>
    Task<ProtonPrefixInfo> InspectPrefixAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new Proton prefix directory structure and optionally initializes it immediately.
    /// </summary>
    /// <param name="options">Options describing the prefix name/path, Proton installation, and architecture.</param>
    /// <param name="cancellationToken">Token to cancel creation and initialization.</param>
    Task<ProtonPrefix> CreateAsync(PrefixOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes an existing Proton prefix from disk.
    /// </summary>
    /// <param name="prefix">The prefix to delete.</param>
    /// <param name="stopRunningProcesses">When <see langword="true"/>, stops active processes before deleting.</param>
    /// <param name="cancellationToken">Token to cancel stopping processes or deletion.</param>
    Task DeleteAsync(ProtonPrefix prefix, bool stopRunningProcesses = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes an existing Proton prefix identified by name or path.
    /// </summary>
    /// <param name="nameOrPath">The prefix name under <see cref="PrefixesRootPath"/> or full path.</param>
    /// <param name="stopRunningProcesses">When <see langword="true"/>, stops active processes before deleting.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    Task<bool> DeleteAsync(string nameOrPath, bool stopRunningProcesses = false, CancellationToken cancellationToken = default);
}
