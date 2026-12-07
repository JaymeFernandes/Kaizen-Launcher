using Kaizen.ProtonPrefixes.Internal;
using Kaizen.ProtonPrefixes.Models;
using Kaizen.ProtonPrefixes.Models.Options;

namespace Kaizen.ProtonPrefixes.Proton;

/// <summary>
/// Manages creation, discovery, inspection, and removal of Proton prefixes on Linux.
/// </summary>
public sealed class ProtonPrefixManager
{
    private readonly ProtonPrefixManagerOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonPrefixManager"/> class with default options.
    /// </summary>
    public ProtonPrefixManager() : this(new ProtonPrefixManagerOptions())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonPrefixManager"/> class.
    /// </summary>
    /// <param name="options">Manager configuration options.</param>
    public ProtonPrefixManager(ProtonPrefixManagerOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        Discovery = new ProtonDiscovery();

        string root = !string.IsNullOrWhiteSpace(options.PrefixesRootPath)
            ? Path.GetFullPath(LinuxNative.ExpandUserHome(options.PrefixesRootPath))
            : Path.Combine(LinuxNative.GetXdgDataHome(preferHostInFlatpak: true), "kaizen", "prefixes");

        PrefixesRootPath = LinuxNative.TrimTrailingSeparator(root);
        if (PrefixesRootPath == "/")
        {
            throw new ArgumentException("PrefixesRootPath cannot be the filesystem root.", nameof(options));
        }
    }

    /// <summary>
    /// Gets the resolved root directory where managed prefixes are stored.
    /// </summary>
    public string PrefixesRootPath { get; }

    /// <summary>
    /// Gets the discovery service used to locate Steam and Proton installations.
    /// </summary>
    public ProtonDiscovery Discovery { get; }

    /// <summary>
    /// Discovers all available Proton installations on the system.
    /// </summary>
    /// <param name="additionalSearchPaths">Optional extra directories to scan for Proton builds.</param>
    public IReadOnlyList<ProtonInstallation> DiscoverProtonInstallations(
        IEnumerable<string>? additionalSearchPaths = null)
    {
        IEnumerable<string> combinedExtra = additionalSearchPaths is null
            ? _options.AdditionalProtonSearchPaths
            : _options.AdditionalProtonSearchPaths.Concat(additionalSearchPaths);

        return Discovery.DiscoverProtonInstallations(combinedExtra, _options.AdditionalSteamPaths);
    }

    /// <summary>
    /// Discovers Steam installations (both traditional and Flatpak) on the system.
    /// </summary>
    public IReadOnlyList<SteamInstallation> DiscoverSteamInstallations()
    {
        return Discovery.DiscoverSteamInstallations(_options.AdditionalSteamPaths);
    }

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

            if (Directory.Exists(PrefixesRootPath))
            {
                foreach (string directory in Directory.EnumerateDirectories(PrefixesRootPath)
                             .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string dirName = Path.GetFileName(directory);
                    if (dirName.StartsWith('.'))
                    {
                        continue;
                    }

                    ProtonPrefixLayout layout = PrefixInspector.DetectLayout(directory);
                    if (!PrefixInspector.ValidateLayout(layout, out _))
                    {
                        continue;
                    }

                    string resolvedRoot = LinuxNative.ResolvePathFollowingSymlinks(layout.RootPath);
                    if (seenRoots.Add(resolvedRoot))
                    {
                        prefixes.Add(new ProtonPrefix(layout, Discovery, proton: null, _options, PrefixArchitecture.Unknown));
                    }
                }
            }

            if (_options.IncludeSteamCompatDataInListing)
            {
                foreach (SteamInstallation steam in DiscoverSteamInstallations())
                {
                    foreach (string library in steam.LibraryPaths)
                    {
                        string compatDataDir = Path.Combine(library, "steamapps", "compatdata");
                        if (!Directory.Exists(compatDataDir))
                        {
                            continue;
                        }

                        foreach (string directory in Directory.EnumerateDirectories(compatDataDir)
                                     .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            ProtonPrefixLayout layout = PrefixInspector.DetectLayout(directory);
                            if (!PrefixInspector.ValidateLayout(layout, out _))
                            {
                                continue;
                            }

                            string resolvedRoot = LinuxNative.ResolvePathFollowingSymlinks(layout.RootPath);
                            if (seenRoots.Add(resolvedRoot))
                            {
                                prefixes.Add(new ProtonPrefix(layout, Discovery, proton: null, _options, PrefixArchitecture.Unknown));
                            }
                        }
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

            ProtonPrefixLayout layout = PrefixInspector.DetectLayout(resolvedPath);
            if (!PrefixInspector.ValidateLayout(layout, out _))
            {
                return null;
            }

            return new ProtonPrefix(layout, Discovery, proton: null, _options, PrefixArchitecture.Unknown);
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
        return Task.Run(() => PrefixInspector.Inspect(path), cancellationToken);
    }

    /// <summary>
    /// Creates a new Proton prefix directory structure and optionally initializes it immediately.
    /// </summary>
    /// <param name="options">Options describing the prefix name/path, Proton installation, and architecture.</param>
    /// <param name="cancellationToken">Token to cancel creation and initialization.</param>
    /// <returns>The created <see cref="ProtonPrefix"/> instance.</returns>
    /// <exception cref="ArgumentException">Thrown when neither <see cref="PrefixOptions.Name"/> nor <see cref="PrefixOptions.TargetPath"/> is valid.</exception>
    /// <exception cref="ProtonInstallationException">Thrown when a specified Proton path is invalid.</exception>
    /// <exception cref="ProtonPrefixException">Thrown when the target directory already exists or is invalid.</exception>
    public async Task<ProtonPrefix> CreateAsync(
        PrefixOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(options.TargetPath) && string.IsNullOrWhiteSpace(options.Name))
        {
            throw new ArgumentException("Either Name or TargetPath must be provided.", nameof(options));
        }

        ProtonInstallation? proton = null;
        if (options.Proton is not null)
        {
            proton = options.Proton;
        }
        else if (!string.IsNullOrWhiteSpace(options.ProtonPath))
        {
            proton = Discovery.InspectInstallation(options.ProtonPath);
        }

        if (options.Architecture == PrefixArchitecture.Win32 &&
            proton is not null &&
            !proton.SupportsWin32)
        {
            throw new ProtonPrefixException(
                $"Proton installation '{proton.DisplayName}' does not support 32-bit prefixes.");
        }

        string targetRoot = ResolveCreateTargetPath(options);
        if (targetRoot == "/" || targetRoot == PrefixesRootPath)
        {
            throw new ProtonPrefixException($"Invalid prefix target path: '{targetRoot}'.");
        }

        if (Directory.Exists(targetRoot) || File.Exists(targetRoot))
        {
            throw new ProtonPrefixException($"A prefix or file already exists at '{targetRoot}'.");
        }

        string pfxDir = Path.Combine(targetRoot, "pfx");
        string driveCDir = Path.Combine(pfxDir, "drive_c");
        string shaderCacheDir = Path.Combine(targetRoot, "shadercache");
        string gstreamerDir = Path.Combine(targetRoot, "gstreamer-1.0");

        try
        {
            Directory.CreateDirectory(targetRoot);
            Directory.CreateDirectory(pfxDir);
            Directory.CreateDirectory(driveCDir);

            if (options.EnableCasefold)
            {
                _ = LinuxNative.TryEnableCasefold(driveCDir);
            }

            Directory.CreateDirectory(shaderCacheDir);
            Directory.CreateDirectory(gstreamerDir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryCleanupFailedCreate(targetRoot);
            throw new ProtonPrefixException($"Failed to create prefix directory structure at '{targetRoot}': {ex.Message}", ex);
        }

        ProtonPrefixLayout layout = PrefixInspector.DetectLayout(targetRoot);
        var prefix = new ProtonPrefix(layout, Discovery, proton, _options, options.Architecture);

        if (options.Initialize)
        {
            try
            {
                await prefix.InitializeAsync(options.InitializeOptions, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                TryCleanupFailedCreate(targetRoot);
                throw;
            }
        }

        return prefix;
    }

    /// <summary>
    /// Removes an existing Proton prefix from disk.
    /// </summary>
    /// <param name="prefix">The prefix to delete.</param>
    /// <param name="stopRunningProcesses">When <see langword="true"/>, stops active processes before deleting; otherwise throws <see cref="PrefixInUseException"/>.</param>
    /// <param name="cancellationToken">Token to cancel stopping processes or deletion.</param>
    public async Task DeleteAsync(
        ProtonPrefix prefix,
        bool stopRunningProcesses = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        cancellationToken.ThrowIfCancellationRequested();

        string rootPath = prefix.RootPath;
        if (rootPath == "/" || string.Equals(rootPath, PrefixesRootPath, StringComparison.Ordinal))
        {
            throw new ProtonPrefixException($"Refusing to delete protected directory '{rootPath}'.");
        }

        if (!Directory.Exists(rootPath))
        {
            return;
        }

        var rootDirInfo = new DirectoryInfo(rootPath);
        if (rootDirInfo.LinkTarget is not null)
        {
            throw new ProtonPrefixException($"Refusing to delete a symbolic link prefix root: '{rootPath}'.");
        }

        IReadOnlyList<int> activePids = prefix.GetActiveProcessIds();
        if (activePids.Count > 0)
        {
            if (!stopRunningProcesses)
            {
                throw new PrefixInUseException(rootPath, activePids);
            }

            await prefix.StopProcessesAsync(force: false, cancellationToken).ConfigureAwait(false);

            activePids = prefix.GetActiveProcessIds();
            if (activePids.Count > 0)
            {
                await prefix.StopProcessesAsync(force: true, cancellationToken).ConfigureAwait(false);
            }
        }

        await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Removes an existing Proton prefix identified by name or path.
    /// </summary>
    /// <param name="nameOrPath">The prefix name under <see cref="PrefixesRootPath"/> or full path.</param>
    /// <param name="stopRunningProcesses">When <see langword="true"/>, stops active processes before deleting.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns><see langword="true"/> if a prefix existed and was deleted; <see langword="false"/> if not found.</returns>
    public async Task<bool> DeleteAsync(
        string nameOrPath,
        bool stopRunningProcesses = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameOrPath);

        string resolvedPath = ResolveNameOrPath(nameOrPath);
        if (!Directory.Exists(resolvedPath))
        {
            return false;
        }

        ProtonPrefixLayout layout = PrefixInspector.DetectLayout(resolvedPath);
        if (!PrefixInspector.ValidateLayout(layout, out string? error))
        {
            throw new ProtonPrefixException($"Cannot delete '{resolvedPath}': {error}");
        }

        var prefix = new ProtonPrefix(layout, Discovery, proton: null, _options, PrefixArchitecture.Unknown);
        await DeleteAsync(prefix, stopRunningProcesses, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private string ResolveNameOrPath(string nameOrPath)
    {
        string expanded = LinuxNative.ExpandUserHome(nameOrPath);
        if (Path.IsPathRooted(expanded) ||
            expanded.Contains(Path.DirectorySeparatorChar) ||
            expanded.Contains(Path.AltDirectorySeparatorChar))
        {
            return LinuxNative.TrimTrailingSeparator(Path.GetFullPath(expanded));
        }

        return LinuxNative.TrimTrailingSeparator(Path.Combine(PrefixesRootPath, expanded));
    }

    private string ResolveCreateTargetPath(PrefixOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.TargetPath))
        {
            return LinuxNative.TrimTrailingSeparator(
                Path.GetFullPath(LinuxNative.ExpandUserHome(options.TargetPath)));
        }

        string safeName = SanitizePrefixDirectoryName(options.Name!);
        return LinuxNative.TrimTrailingSeparator(Path.Combine(PrefixesRootPath, safeName));
    }

    private static string SanitizePrefixDirectoryName(string name)
    {
        string trimmed = name.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed is "." or "..")
        {
            throw new ArgumentException("Prefix name cannot be empty or a relative directory token.", nameof(name));
        }

        if (trimmed.Contains('/') || trimmed.Contains('\\') || trimmed.Contains('\0'))
        {
            throw new ArgumentException("Prefix name cannot contain path separators or null characters.", nameof(name));
        }

        return trimmed;
    }

    private static void TryCleanupFailedCreate(string targetRoot)
    {
        try
        {
            if (Directory.Exists(targetRoot))
            {
                Directory.Delete(targetRoot, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
