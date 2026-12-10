// Why: Handles prefix initialization, updates, validation, inspection refresh, and Proton file cleanup.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Exceptions;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Domain.Options;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;

namespace Kaizen.ProtonPrefixes.Core.Prefixes;

public partial class ProtonPrefix
{
    /// <summary>
    /// Gets the detected internal filesystem layout for this prefix.
    /// </summary>
    public ProtonPrefixLayout Layout { get; private set; }

    /// <summary>
    /// Re-inspects the filesystem layout of this prefix.
    /// </summary>
    public void Refresh()
    {
        Layout = _inspector.DetectLayout(Layout.RootPath);
        Proton ??= TryResolveConfiguredProton(Layout);
    }

    /// <summary>
    /// Validates whether the prefix directory structure is structurally valid.
    /// </summary>
    /// <param name="validationError">When returning <see langword="false"/>, contains the reason validation failed.</param>
    /// <returns><see langword="true"/> if the prefix layout is valid; otherwise <see langword="false"/>.</returns>
    public bool Validate(out string? validationError)
    {
        Refresh();
        return _inspector.ValidateLayout(Layout, out validationError);
    }

    /// <summary>
    /// Returns <see langword="true"/> if the prefix directory structure is valid.
    /// </summary>
    public bool IsValid() => Validate(out _);

    /// <summary>
    /// Returns <see langword="true"/> if the prefix has already been initialized with Wine/Proton system files and registry hives.
    /// </summary>
    public bool IsInitialized()
    {
        Refresh();
        return _inspector.IsInitialized(Layout);
    }

    /// <summary>
    /// Gets detailed metadata and status information for this prefix.
    /// </summary>
    public ProtonPrefixInfo GetInfo()
    {
        Refresh();
        return _inspector.Inspect(Layout.RootPath);
    }

    /// <summary>
    /// Asynchronously gathers detailed metadata and status information for this prefix.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the inspection.</param>
    public Task<ProtonPrefixInfo> GetInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(GetInfo, cancellationToken);
    }

    /// <summary>
    /// Initializes (or repairs) the Proton prefix using Proton's native setup pipeline and <c>wineboot -u</c>.
    /// </summary>
    /// <param name="options">Optional initialization parameters.</param>
    /// <param name="cancellationToken">Token to cancel initialization and terminate any spawned child processes.</param>
    /// <returns>The <see cref="ProtonProcessResult"/> of the initialization command.</returns>
    /// <exception cref="ProtonInstallationException">Thrown when no valid Proton installation is available.</exception>
    /// <exception cref="ProtonPrefixException">Thrown when an unsupported architecture or invalid layout is encountered.</exception>
    /// <exception cref="ProtonProcessException">Thrown when Proton fails to initialize the prefix.</exception>
    public async Task<ProtonProcessResult> InitializeAsync(
        PrefixInitializeOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        options ??= new PrefixInitializeOptions();

        ProtonInstallation proton = ResolveProtonForOperation(options.Proton, options.ProtonPath);
        PrefixArchitecture targetArch = _requestedArchitecture != PrefixArchitecture.Unknown
            ? _requestedArchitecture
            : PrefixArchitecture.Win64;

        if (options.UseWow64 == true)
        {
            targetArch = PrefixArchitecture.Wow64;
        }

        if (targetArch == PrefixArchitecture.Win32 && !proton.SupportsWin32)
        {
            throw new ProtonPrefixException(
                $"Proton installation '{proton.DisplayName}' does not ship 32-bit Unix Wine libraries (i386-unix/ntdll.so) required for Win32 prefixes.");
        }

        EnsureDirectoryStructure(enableCasefold: true);
        Refresh();

        var launchOptions = new ProtonLaunchOptions
        {
            Verb = ProtonVerb.WaitForExitAndRun,
            ExecutionBackend = options.ExecutionBackend,
            UseSteamRuntimeIfAvailable = options.UseSteamRuntimeIfAvailable,
            SteamClientInstallPath = options.SteamClientInstallPath,
            GameId = options.GameId,
            SteamAppId = options.SteamAppId,
            Store = options.Store,
            Architecture = targetArch,
            EnvironmentVariables = options.EnvironmentVariables,
            Timeout = options.Timeout
        };

        ProtonProcessResult result = await ExecuteProtonCommandAsync(
            proton,
            targetCommand: "wineboot",
            arguments: ["-u"],
            launchOptions,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success)
        {
            throw new ProtonProcessException(
                $"Proton prefix initialization failed with exit code {result.ExitCode}.",
                result.ExitCode,
                result.StandardOutput,
                result.StandardError);
        }

        await WaitForInitializationFilesAsync(TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
        Proton = proton;
        Refresh();

        if (!IsInitialized())
        {
            throw new ProtonProcessException(
                $"Proton initialization completed but expected prefix files were not created in '{WinePrefixPath}'.",
                result.ExitCode,
                result.StandardOutput,
                result.StandardError);
        }

        return result;
    }

    /// <summary>
    /// Runs a prefix update pass (<c>wineboot -u</c>) using the associated Proton installation.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    public async Task<ProtonProcessResult> UpdateAsync(CancellationToken cancellationToken = default)
    {
        ProtonInstallation proton = ResolveProtonForOperation(null, null);
        var options = new ProtonLaunchOptions
        {
            Verb = ProtonVerb.WaitForExitAndRun,
            ExecutionBackend = _managerOptions.DefaultExecutionBackend,
            UseSteamRuntimeIfAvailable = _managerOptions.UseSteamRuntimeIfAvailable
        };

        ProtonProcessResult result = await ExecuteProtonCommandAsync(
            proton,
            targetCommand: "wineboot",
            arguments: ["-u"],
            options,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success)
        {
            throw new ProtonProcessException(
                $"Proton prefix update failed with exit code {result.ExitCode}.",
                result.ExitCode,
                result.StandardOutput,
                result.StandardError);
        }

        Refresh();
        return result;
    }

    /// <summary>
    /// Executes Proton's <c>destroyprefix</c> verb to remove Proton-tracked files and <c>version</c> from the compatdata directory.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    public async Task<ProtonProcessResult> DestroyProtonFilesAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<int> activePids = GetActiveProcessIds();
        if (activePids.Count > 0)
        {
            throw new PrefixInUseException(RootPath, activePids);
        }

        ProtonInstallation proton = ResolveProtonForOperation(null, null);
        var options = new ProtonLaunchOptions
        {
            Verb = ProtonVerb.DestroyPrefix,
            ExecutionBackend = ProtonExecutionBackend.DirectProton,
            UseSteamRuntimeIfAvailable = false
        };

        ProtonProcessResult result = await ExecuteProtonCommandAsync(
            proton,
            targetCommand: string.Empty,
            arguments: [],
            options,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success)
        {
            throw new ProtonProcessException(
                $"Proton destroyprefix failed with exit code {result.ExitCode}.",
                result.ExitCode,
                result.StandardOutput,
                result.StandardError);
        }

        Refresh();
        return result;
    }

    internal void EnsureDirectoryStructure(bool enableCasefold)
    {
        Directory.CreateDirectory(Layout.RootPath);

        if (Layout.LayoutKind is PrefixLayoutKind.ProtonCompatData or PrefixLayoutKind.Unknown)
        {
            Directory.CreateDirectory(Layout.WinePrefixPath);
            Layout = _inspector.DetectLayout(Layout.RootPath);
        }

        bool driveCCreatedEmpty = !Directory.Exists(Layout.DriveCPath);
        Directory.CreateDirectory(Layout.DriveCPath);
        if (enableCasefold && driveCCreatedEmpty)
        {
            _ = LinuxSyscalls.TryEnableCasefold(Layout.DriveCPath);
        }

        Directory.CreateDirectory(Layout.ShaderCachePath);
        Directory.CreateDirectory(Path.Combine(Layout.RootPath, "gstreamer-1.0"));
    }

    private async Task WaitForInitializationFilesAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (!IsInitialized() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100, cancellationToken).ConfigureAwait(false);
        }
    }
}
