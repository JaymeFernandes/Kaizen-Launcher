// Why: Represents a single Proton/Wine prefix entity, coordinating path translation and process shutdown.

using Kaizen.ProtonPrefixes.Domain.Abstractions;
using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Exceptions;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Domain.Options;
using Kaizen.ProtonPrefixes.Infrastructure.Discovery;
using Kaizen.ProtonPrefixes.Infrastructure.Execution;
using Kaizen.ProtonPrefixes.Infrastructure.Inspection;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;

namespace Kaizen.ProtonPrefixes.Core.Prefixes;

/// <summary>
/// Represents an individual Proton or Wine prefix and provides lifecycle, inspection, and process execution operations.
/// </summary>
public partial class ProtonPrefix
{
    private readonly IProtonDiscovery _discovery;
    private readonly IPrefixInspector _inspector;
    private readonly ProtonPrefixManagerOptions _managerOptions;
    private readonly PrefixArchitecture _requestedArchitecture;
    private readonly IProcessRunner _processRunner;

    /// <summary>
    /// Initializes a new <see cref="ProtonPrefix"/> instance for an existing or newly created prefix path.
    /// </summary>
    /// <param name="prefixPath">The path to the prefix root (or <c>pfx</c> directory).</param>
    /// <param name="proton">Optional Proton installation associated with this prefix.</param>
    /// <param name="managerOptions">Optional manager configuration.</param>
    public ProtonPrefix(
        string prefixPath,
        ProtonInstallation? proton = null,
        ProtonPrefixManagerOptions? managerOptions = null)
        : this(
            PrefixInspector.Default.DetectLayout(prefixPath),
            new ProtonDiscovery(),
            PrefixInspector.Default,
            proton,
            managerOptions ?? new ProtonPrefixManagerOptions(),
            PrefixArchitecture.Unknown,
            new ProcessRunner())
    {
    }

    internal ProtonPrefix(
        ProtonPrefixLayout layout,
        IProtonDiscovery discovery,
        IPrefixInspector inspector,
        ProtonInstallation? proton,
        ProtonPrefixManagerOptions managerOptions,
        PrefixArchitecture requestedArchitecture,
        IProcessRunner? processRunner = null)
    {
        Layout = layout ?? throw new ArgumentNullException(nameof(layout));
        _discovery = discovery ?? throw new ArgumentNullException(nameof(discovery));
        _inspector = inspector ?? throw new ArgumentNullException(nameof(inspector));
        _managerOptions = managerOptions ?? throw new ArgumentNullException(nameof(managerOptions));
        _requestedArchitecture = requestedArchitecture;
        _processRunner = processRunner ?? new ProcessRunner();
        Proton = proton ?? TryResolveConfiguredProton(layout);
    }

    /// <summary>
    /// Gets the directory name of the prefix.
    /// </summary>
    public string Name
    {
        get
        {
            string name = Path.GetFileName(Layout.RootPath);
            return string.IsNullOrEmpty(name) ? Layout.RootPath : name;
        }
    }

    /// <summary>
    /// Gets the resolved root directory of the prefix (the <c>STEAM_COMPAT_DATA_PATH</c> for Proton prefixes).
    /// </summary>
    public string RootPath => Layout.RootPath;

    /// <summary>
    /// Gets the resolved Wine prefix directory (<c>pfx/</c> for Proton compatdata layouts, or <see cref="RootPath"/>).
    /// </summary>
    public string WinePrefixPath => Layout.WinePrefixPath;

    /// <summary>
    /// Gets the currently associated Proton installation, if known.
    /// </summary>
    public ProtonInstallation? Proton { get; private set; }

    /// <summary>
    /// Returns the process IDs of live OS processes currently referencing this prefix via <c>WINEPREFIX</c> or <c>STEAM_COMPAT_DATA_PATH</c>.
    /// </summary>
    public IReadOnlyList<int> GetActiveProcessIds()
    {
        return LinuxProcMonitor.GetActiveProcessIdsForPrefix(Layout.RootPath, Layout.WinePrefixPath);
    }

    /// <summary>
    /// Returns <see langword="true"/> if any live OS process is currently using this prefix.
    /// </summary>
    public bool HasActiveProcesses() => GetActiveProcessIds().Count > 0;

    /// <summary>
    /// Converts a Linux host path to its corresponding Windows path inside this prefix using <c>proton getcompatpath</c>.
    /// </summary>
    /// <param name="linuxPath">Absolute or relative Linux host path.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    public async Task<string> ConvertToWindowsPathAsync(
        string linuxPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(linuxPath);
        ProtonInstallation proton = ResolveProtonForOperation(null, null);

        var options = new ProtonLaunchOptions
        {
            Verb = ProtonVerb.GetCompatPath,
            ExecutionBackend = ProtonExecutionBackend.DirectProton,
            UseSteamRuntimeIfAvailable = false
        };

        ProtonProcessResult result = await ExecuteProtonCommandAsync(
            proton,
            linuxPath,
            [],
            options,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success)
        {
            throw new ProtonProcessException(
                $"Failed to convert '{linuxPath}' to a Windows path (exit code {result.ExitCode}).",
                result.ExitCode,
                result.StandardOutput,
                result.StandardError);
        }

        return result.StandardOutput.Trim();
    }

    /// <summary>
    /// Converts a Windows path inside this prefix to its corresponding Linux host path using <c>proton getnativepath</c>.
    /// </summary>
    /// <param name="windowsPath">Windows path (for example, <c>C:\windows\system32</c>).</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    public async Task<string> ConvertToLinuxPathAsync(
        string windowsPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowsPath);
        ProtonInstallation proton = ResolveProtonForOperation(null, null);

        var options = new ProtonLaunchOptions
        {
            Verb = ProtonVerb.GetNativePath,
            ExecutionBackend = ProtonExecutionBackend.DirectProton,
            UseSteamRuntimeIfAvailable = false
        };

        ProtonProcessResult result = await ExecuteProtonCommandAsync(
            proton,
            windowsPath,
            [],
            options,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success)
        {
            throw new ProtonProcessException(
                $"Failed to convert '{windowsPath}' to a Linux path (exit code {result.ExitCode}).",
                result.ExitCode,
                result.StandardOutput,
                result.StandardError);
        }

        return result.StandardOutput.Trim();
    }

    /// <summary>
    /// Stops all active Wine/Proton processes associated with this prefix.
    /// </summary>
    /// <param name="force">When <see langword="true"/>, escalates immediately to <c>wineserver -k9</c> and <c>SIGKILL</c> for remaining processes.</param>
    /// <param name="cancellationToken">Token to cancel waiting for shutdown.</param>
    public async Task StopProcessesAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ProtonInstallation? proton = Proton ?? TryResolveConfiguredProton(Layout);
        string? wineserverBin = proton?.WineserverBinaryPath;

        // Step 1: Attempt graceful/forced shutdown via wineserver using CommandBuilder + ProcessRunner.
        if (!string.IsNullOrEmpty(wineserverBin) && File.Exists(wineserverBin) && Directory.Exists(Layout.WinePrefixPath))
        {
            var env = new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["WINEPREFIX"] = Layout.WinePrefixPath,
                ["PATH"] = System.Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/bin"
            };

            var wineserverBuilder = new CommandBuilder()
                .WithFileName(wineserverBin)
                .WithWorkingDirectory(Layout.WinePrefixPath)
                .WithEnvironmentVariables(env)
                .WithInheritEnvironment(false)
                .WithTimeout(TimeSpan.FromSeconds(10));

            try
            {
                string killFlag = force ? "-k9" : "-k";
                CommandConfig killCommand = wineserverBuilder
                    .WithArguments(killFlag)
                    .Build();
                _ = await _processRunner.RunAsync(killCommand, cancellationToken).ConfigureAwait(false);

                CommandConfig waitCommand = wineserverBuilder
                    .WithArguments("-w")
                    .Build();
                _ = await _processRunner.RunAsync(waitCommand, cancellationToken).ConfigureAwait(false);
            }
            catch (ProtonProcessException)
            {
                // Best effort via wineserver; proceed to direct /proc cleanup below if needed.
            }
        }

        // Step 2: Signal any remaining OS processes holding WINEPREFIX or STEAM_COMPAT_DATA_PATH.
        IReadOnlyList<int> remainingPids = GetActiveProcessIds();
        if (remainingPids.Count == 0)
        {
            return;
        }

        int signal = force ? LinuxSyscalls.SIGKILL : LinuxSyscalls.SIGTERM;
        foreach (int pid in remainingPids)
        {
            _ = LinuxSyscalls.TrySendSignal(pid, signal);
        }

        if (!force)
        {
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(3);
            while (DateTime.UtcNow < deadline && GetActiveProcessIds().Count > 0)
            {
                await Task.Delay(100, cancellationToken).ConfigureAwait(false);
            }

            foreach (int pid in GetActiveProcessIds())
            {
                _ = LinuxSyscalls.TrySendSignal(pid, LinuxSyscalls.SIGKILL);
            }
        }
    }
}
