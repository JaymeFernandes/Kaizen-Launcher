using Kaizen.ProtonPrefixes.Internal;
using Kaizen.ProtonPrefixes.Models;
using Kaizen.ProtonPrefixes.Models.Options;

namespace Kaizen.ProtonPrefixes.Proton;

public partial class ProtonPrefix
{
    /// <summary>
    /// Executes an application or tool inside this prefix using Proton.
    /// </summary>
    /// <param name="executable">Path to a Windows/Linux executable or built-in Wine command (for example, <c>winecfg</c>).</param>
    /// <param name="arguments">Arguments passed to <paramref name="executable"/>.</param>
    /// <param name="options">Optional launch configuration.</param>
    /// <param name="cancellationToken">Token to cancel and clean up the process.</param>
    public async Task<ProtonProcessResult> RunAsync(
        string executable,
        IEnumerable<string>? arguments = null,
        ProtonLaunchOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executable);
        ProtonInstallation proton = ResolveProtonForOperation(null, null);

        options ??= new ProtonLaunchOptions
        {
            ExecutionBackend = _managerOptions.DefaultExecutionBackend,
            UseSteamRuntimeIfAvailable = _managerOptions.UseSteamRuntimeIfAvailable
        };

        return await ExecuteProtonCommandAsync(
            proton,
            executable,
            arguments?.ToArray() ?? [],
            options,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Executes a command directly inside an already-initialized prefix using Proton's <c>runinprefix</c> verb
    /// (bypassing Proton's prefix setup/update step).
    /// </summary>
    /// <param name="command">The executable or Wine builtin command to execute.</param>
    /// <param name="arguments">Arguments passed to <paramref name="command"/>.</param>
    /// <param name="options">Optional launch configuration.</param>
    /// <param name="cancellationToken">Token to cancel and clean up the process.</param>
    public Task<ProtonProcessResult> RunInPrefixAsync(
        string command,
        IEnumerable<string>? arguments = null,
        ProtonLaunchOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new ProtonLaunchOptions();
        var runInPrefixOptions = new ProtonLaunchOptions
        {
            Verb = ProtonVerb.RunInPrefix,
            ExecutionBackend = options.ExecutionBackend,
            UseSteamRuntimeIfAvailable = options.UseSteamRuntimeIfAvailable,
            InstallPath = options.InstallPath,
            WorkingDirectory = options.WorkingDirectory,
            SteamClientInstallPath = options.SteamClientInstallPath,
            GameId = options.GameId,
            SteamAppId = options.SteamAppId,
            Store = options.Store,
            Architecture = options.Architecture,
            EnableProtonLog = options.EnableProtonLog,
            ProtonLogDirectory = options.ProtonLogDirectory,
            DllOverrides = options.DllOverrides,
            EnvironmentVariables = options.EnvironmentVariables,
            Timeout = options.Timeout
        };

        return RunAsync(command, arguments, runInPrefixOptions, cancellationToken);
    }

    private async Task<ProtonProcessResult> ExecuteProtonCommandAsync(
        ProtonInstallation proton,
        string targetCommand,
        IReadOnlyList<string> arguments,
        ProtonLaunchOptions options,
        CancellationToken cancellationToken)
    {
        SteamRuntimeInstallation? runtime = ResolveRuntimeIfRequested(
            proton,
            options.UseSteamRuntimeIfAvailable,
            options.ExecutionBackend,
            out string? umuLauncher);

        Dictionary<string, string?> env = BuildEnvironment(options, proton);

        string executable;
        var argv = new List<string>();
        string verbString = ProtonEnvironmentBuilder.FormatVerb(options.Verb);

        if (options.ExecutionBackend == ProtonExecutionBackend.UmuLauncher ||
            (options.ExecutionBackend == ProtonExecutionBackend.Auto &&
             runtime is null &&
             proton.RequiredRuntime != SteamLinuxRuntimeKind.None &&
             umuLauncher is not null))
        {
            if (umuLauncher is null)
            {
                throw new ProtonInstallationException(
                    "UMU execution backend was requested, but 'umu-run' was not found on the system.");
            }

            if (!env.ContainsKey("GAMEID"))
            {
                env["GAMEID"] = "umu-default";
            }
            if (!env.ContainsKey("UMU_ID"))
            {
                env["UMU_ID"] = env["GAMEID"];
            }
            if (!env.ContainsKey("STORE"))
            {
                env["STORE"] = "none";
            }

            executable = umuLauncher;
            if (!string.IsNullOrEmpty(targetCommand))
            {
                argv.Add(targetCommand);
                argv.AddRange(arguments);
            }
            else
            {
                argv.Add(string.Empty);
            }
        }
        else if (runtime is not null)
        {
            BuildRuntimeWrappedInvocation(runtime, proton, verbString, targetCommand, arguments, out executable, argv);
        }
        else
        {
            executable = proton.ProtonExecutablePath;
            argv.Add(verbString);
            if (!string.IsNullOrEmpty(targetCommand))
            {
                argv.Add(targetCommand);
                argv.AddRange(arguments);
            }
        }

        string? workingDir = !string.IsNullOrWhiteSpace(options.WorkingDirectory)
            ? Path.GetFullPath(LinuxNative.ExpandUserHome(options.WorkingDirectory))
            : Layout.RootPath;


        return await ProcessRunner.RunAsync(
            executable,
            argv,
            env,
            workingDir,
            options.Timeout,
            cancellationToken).ConfigureAwait(false);
    }

    private static void BuildRuntimeWrappedInvocation(
       SteamRuntimeInstallation runtime,
       ProtonInstallation proton,
       string verbString,
       string targetCommand,
       IReadOnlyList<string> arguments,
       out string executable,
       List<string> argv)
    {
        if (runtime.Kind == SteamLinuxRuntimeKind.Scout)
        {
            executable = runtime.EntryPointPath;
            argv.Add(proton.ProtonExecutablePath);
            argv.Add(verbString);
            if (!string.IsNullOrEmpty(targetCommand))
            {
                argv.Add(targetCommand);
                argv.AddRange(arguments);
            }
            return;
        }

        executable = runtime.EntryPointPath;
        if (!string.IsNullOrWhiteSpace(runtime.CommandLineTemplate))
        {
            string[] tokens = runtime.CommandLineTemplate
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            // First token is the entry-point binary (e.g. "/_v2-entry-point"); append remaining wrapper args.
            for (int i = 1; i < tokens.Length; i++)
            {
                argv.Add(tokens[i].Replace("%verb%", verbString, StringComparison.Ordinal));
            }

            if (!argv.Contains("--", StringComparer.Ordinal))
            {
                argv.Add("--");
            }
        }
        else
        {
            argv.Add($"--verb={verbString}");
            argv.Add("--");
        }

        argv.Add(proton.ProtonExecutablePath);
        argv.Add(verbString);
        if (!string.IsNullOrEmpty(targetCommand))
        {
            argv.Add(targetCommand);
            argv.AddRange(arguments);
        }
    }
}