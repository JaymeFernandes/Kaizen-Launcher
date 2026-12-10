// Why: Isolates read-only enumeration, lookup, and inspection of existing prefixes from creation/deletion mutations.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;

namespace Kaizen.ProtonPrefixes.Core.Prefixes;

public sealed partial class ProtonPrefixManager
{
    /// <summary>
    /// Lists all prefixes found in <see cref="PrefixesRootPath"/> (and optionally Steam <c>compatdata</c> directories).
    /// </summary>
    /// <param name="cancellationToken">Token to cancel enumeration.</param>
    /// <returns>A read-only list of discovered <see cref="ProtonPrefix"/> instances.</returns>
    public Task<IReadOnlyList<ProtonPrefix>> GetPrefixesAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<ProtonPrefix>>(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var seenRoots = new HashSet<string>(StringComparer.Ordinal);
            var prefixes = new List<ProtonPrefix>();

            ScanPrefixDirectory(PrefixesRootPath, skipHiddenDirectories: true, seenRoots, prefixes, cancellationToken);

            if (_options.IncludeSteamCompatDataInListing)
            {
                foreach (SteamInstallation steam in DiscoverSteamInstallations())
                {
                    foreach (string library in steam.LibraryPaths)
                    {
                        string compatDataDir = Path.Combine(library, "steamapps", "compatdata");
                        ScanPrefixDirectory(compatDataDir, skipHiddenDirectories: false, seenRoots, prefixes, cancellationToken);
                    }
                }
            }

            return prefixes;
        }, cancellationToken);
    }

    /// <summary>
    /// Gets an existing prefix by name (under <see cref="PrefixesRootPath"/>) or by path.
    /// </summary>
    /// <param name="nameOrPath">The prefix directory name or an absolute/relative filesystem path.</param>
    /// <param name="cancellationToken">Token to cancel inspection.</param>
    /// <returns>The <see cref="ProtonPrefix"/> if found and valid; otherwise <see langword="null"/>.</returns>
    public Task<ProtonPrefix?> GetPrefixAsync(
        string nameOrPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameOrPath);

        return Task.Run<ProtonPrefix?>(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            string resolvedPath = ResolveNameOrPath(nameOrPath);
            if (!Directory.Exists(resolvedPath))
            {
                return null;
            }

            ProtonPrefixLayout layout = _inspector.DetectLayout(resolvedPath);
            if (!_inspector.ValidateLayout(layout, out _))
            {
                return null;
            }

            return new ProtonPrefix(
                layout,
                Discovery,
                _inspector,
                proton: null,
                _options,
                PrefixArchitecture.Unknown,
                _processRunner);
        }, cancellationToken);
    }

    /// <summary>
    /// Inspects any directory path as a Proton or Wine prefix and returns detailed status metadata.
    /// </summary>
    /// <param name="path">Path to inspect.</param>
    /// <param name="cancellationToken">Token to cancel inspection.</param>
    public Task<ProtonPrefixInfo> InspectPrefixAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Task.Run(() => _inspector.Inspect(path), cancellationToken);
    }

    private void ScanPrefixDirectory(
        string baseDirectory,
        bool skipHiddenDirectories,
        HashSet<string> seenRoots,
        List<ProtonPrefix> prefixes,
        CancellationToken cancellationToken)
    {
        if (!Directory.Exists(baseDirectory))
        {
            return;
        }

        foreach (string directory in Directory.EnumerateDirectories(baseDirectory)
                     .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string dirName = Path.GetFileName(directory);
            if (skipHiddenDirectories && dirName.StartsWith('.'))
            {
                continue;
            }

            ProtonPrefixLayout layout = _inspector.DetectLayout(directory);
            if (!_inspector.ValidateLayout(layout, out _))
            {
                continue;
            }

            string resolvedRoot = LinuxPathUtilities.ResolvePathFollowingSymlinks(layout.RootPath);
            if (seenRoots.Add(resolvedRoot))
            {
                prefixes.Add(new ProtonPrefix(
                    layout,
                    Discovery,
                    _inspector,
                    proton: null,
                    _options,
                    PrefixArchitecture.Unknown,
                    _processRunner));
            }
        }
    }
}
