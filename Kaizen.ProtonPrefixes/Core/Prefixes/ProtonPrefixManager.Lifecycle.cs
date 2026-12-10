// Why: Isolates prefix provisioning (CreateAsync) and safe removal (DeleteAsync) with rollback and process guards.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Exceptions;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Domain.Options;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;

namespace Kaizen.ProtonPrefixes.Core.Prefixes;

public sealed partial class ProtonPrefixManager
{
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

        ProtonInstallation? proton = ResolveCreationProton(options);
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

        CreatePrefixDirectorySkeleton(targetRoot, options.EnableCasefold);

        ProtonPrefixLayout layout = _inspector.DetectLayout(targetRoot);
        var prefix = new ProtonPrefix(
            layout,
            Discovery,
            _inspector,
            proton,
            _options,
            options.Architecture,
            _processRunner);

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

        ProtonPrefixLayout layout = _inspector.DetectLayout(resolvedPath);
        if (!_inspector.ValidateLayout(layout, out string? error))
        {
            throw new ProtonPrefixException($"Cannot delete '{resolvedPath}': {error}");
        }

        var prefix = new ProtonPrefix(
            layout,
            Discovery,
            _inspector,
            proton: null,
            _options,
            PrefixArchitecture.Unknown,
            _processRunner);
        await DeleteAsync(prefix, stopRunningProcesses, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private ProtonInstallation? ResolveCreationProton(PrefixOptions options)
    {
        if (options.Proton is not null)
        {
            return options.Proton;
        }

        return !string.IsNullOrWhiteSpace(options.ProtonPath)
            ? Discovery.InspectInstallation(options.ProtonPath)
            : null;
    }

    private static void CreatePrefixDirectorySkeleton(string targetRoot, bool enableCasefold)
    {
        string pfxDir = Path.Combine(targetRoot, "pfx");
        string driveCDir = Path.Combine(pfxDir, "drive_c");
        string shaderCacheDir = Path.Combine(targetRoot, "shadercache");
        string gstreamerDir = Path.Combine(targetRoot, "gstreamer-1.0");

        try
        {
            Directory.CreateDirectory(targetRoot);
            Directory.CreateDirectory(pfxDir);
            Directory.CreateDirectory(driveCDir);

            if (enableCasefold)
            {
                _ = LinuxSyscalls.TryEnableCasefold(driveCDir);
            }

            Directory.CreateDirectory(shaderCacheDir);
            Directory.CreateDirectory(gstreamerDir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryCleanupFailedCreate(targetRoot);
            throw new ProtonPrefixException($"Failed to create prefix directory structure at '{targetRoot}': {ex.Message}", ex);
        }
    }

    private string ResolveCreateTargetPath(PrefixOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.TargetPath))
        {
            return LinuxPathUtilities.TrimTrailingSeparator(
                Path.GetFullPath(LinuxPathUtilities.ExpandUserHome(options.TargetPath)));
        }

        string safeName = SanitizePrefixDirectoryName(options.Name!);
        return LinuxPathUtilities.TrimTrailingSeparator(Path.Combine(PrefixesRootPath, safeName));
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
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
