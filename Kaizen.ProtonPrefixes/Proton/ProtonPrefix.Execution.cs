using Kaizen.ProtonPrefixes.Execution;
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
        ProtonLaunchOptions runInPrefixOptions = CloneOptionsWithVerb(options ?? new ProtonLaunchOptions(), ProtonVerb.RunInPrefix);
        return RunAsync(command, arguments, runInPrefixOptions, cancellationToken);
    }

    private Task<ProtonProcessResult> ExecuteProtonCommandAsync(
        ProtonInstallation proton,
        string targetCommand,
        IReadOnlyList<string> arguments,
        ProtonLaunchOptions options,
        CancellationToken cancellationToken)
    {
        CommandConfig command = BuildProtonCommand(proton, targetCommand, arguments, options);
        return _processRunner.RunAsync(command, cancellationToken);
    }

    private CommandConfig BuildProtonCommand(
        ProtonInstallation proton,
        string targetCommand,
        IReadOnlyList<string> arguments,
        ProtonLaunchOptions options)
    {
        SteamRuntimeInstallation? runtime = ResolveRuntimeIfRequested(
            proton,
            options.UseSteamRuntimeIfAvailable,
            options.ExecutionBackend,
            out string? umuLauncher);

        Dictionary<string, string?> env = BuildEnvironment(options, proton);
        string verbString = ProtonEnvironmentBuilder.FormatVerb(options.Verb);
        string workingDir = !string.IsNullOrWhiteSpace(options.WorkingDirectory)
            ? Path.GetFullPath(LinuxNative.ExpandUserHome(options.WorkingDirectory))
            : Layout.RootPath;

        var builder = new CommandBuilder()
            .WithWorkingDirectory(workingDir)
            .WithInheritEnvironment(false)
            .WithTimeout(options.Timeout);

        if (ShouldUseUmuBackend(options.ExecutionBackend, runtime, proton, umuLauncher))
        {
            ConfigureUmuCommand(builder, umuLauncher, env, targetCommand, arguments);
        }
        else if (runtime is not null)
        {
            ConfigureRuntimeWrappedCommand(builder, runtime, proton, verbString, targetCommand, arguments);
        }
        else
        {
            ConfigureDirectProtonCommand(builder, proton, verbString, targetCommand, arguments);
        }

        return builder
            .WithEnvironmentVariables(env)
            .Build();
    }

    private static bool ShouldUseUmuBackend(
        ProtonExecutionBackend backend,
        SteamRuntimeInstallation? runtime,
        ProtonInstallation proton,
        string? umuLauncher)
    {
        return backend == ProtonExecutionBackend.UmuLauncher ||
               (backend == ProtonExecutionBackend.Auto &&
                runtime is null &&
                proton.RequiredRuntime != SteamLinuxRuntimeKind.None &&
                umuLauncher is not null);
    }

    private static void ConfigureUmuCommand(
        CommandBuilder builder,
        string? umuLauncher,
        Dictionary<string, string?> env,
        string targetCommand,
        IReadOnlyList<string> arguments)
    {
        if (umuLauncher is null)
        {
            throw new ProtonInstallationException(
                "UMU execution backend was requested, but 'umu-run' was not found on the system.");
        }

        env.TryAdd("GAMEID", "umu-default");
        env.TryAdd("UMU_ID", env["GAMEID"]);
        env.TryAdd("STORE", "none");

        builder.WithFileName(umuLauncher);

        if (!string.IsNullOrEmpty(targetCommand))
        {
            AppendTargetCommand(builder, targetCommand, arguments);
        }
        else
        {
            builder.AddArgument(string.Empty);
        }
    }

    private static void ConfigureRuntimeWrappedCommand(
        CommandBuilder builder,
        SteamRuntimeInstallation runtime,
        ProtonInstallation proton,
        string verbString,
        string targetCommand,
        IReadOnlyList<string> arguments)
    {
        builder.WithFileName(runtime.EntryPointPath);

        if (runtime.Kind != SteamLinuxRuntimeKind.Scout)
        {
            builder.AddArguments(BuildRuntimeWrapperArguments(runtime, verbString));
        }

        builder
            .AddArgument(proton.ProtonExecutablePath)
            .AddArgument(verbString);

        AppendTargetCommand(builder, targetCommand, arguments);
    }

    private static void ConfigureDirectProtonCommand(
        CommandBuilder builder,
        ProtonInstallation proton,
        string verbString,
        string targetCommand,
        IReadOnlyList<string> arguments)
    {
        builder
            .WithFileName(proton.ProtonExecutablePath)
            .AddArgument(verbString);

        AppendTargetCommand(builder, targetCommand, arguments);
    }

    private static IReadOnlyList<string> BuildRuntimeWrapperArguments(
        SteamRuntimeInstallation runtime,
        string verbString)
    {
        var wrapperArgs = new List<string>();

        if (!string.IsNullOrWhiteSpace(runtime.CommandLineTemplate))
        {
            string[] tokens = runtime.CommandLineTemplate
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            // First token is the entry-point binary (e.g. "/_v2-entry-point"); append remaining wrapper args.
            for (int i = 1; i < tokens.Length; i++)
            {
                wrapperArgs.Add(tokens[i].Replace("%verb%", verbString, StringComparison.Ordinal));
            }

            if (!wrapperArgs.Contains("--", StringComparer.Ordinal))
            {
                wrapperArgs.Add("--");
            }
        }
        else
        {
            wrapperArgs.Add($"--verb={verbString}");
            wrapperArgs.Add("--");
        }

        return wrapperArgs;
    }

    private static void AppendTargetCommand(
        CommandBuilder builder,
        string targetCommand,
        IReadOnlyList<string> arguments)
    {
        if (string.IsNullOrEmpty(targetCommand))
        {
            return;
        }

        builder
            .AddArgument(targetCommand)
            .AddArguments(arguments);
    }

    private static ProtonLaunchOptions CloneOptionsWithVerb(ProtonLaunchOptions source, ProtonVerb verb)
    {
        return new ProtonLaunchOptions
        {
            Verb = verb,
            ExecutionBackend = source.ExecutionBackend,
            UseSteamRuntimeIfAvailable = source.UseSteamRuntimeIfAvailable,
            InstallPath = source.InstallPath,
            WorkingDirectory = source.WorkingDirectory,
            SteamClientInstallPath = source.SteamClientInstallPath,
            GameId = source.GameId,
            SteamAppId = source.SteamAppId,
            Store = source.Store,
            Architecture = source.Architecture,
            EnableProtonLog = source.EnableProtonLog,
            ProtonLogDirectory = source.ProtonLogDirectory,
            DllOverrides = source.DllOverrides,
            EnvironmentVariables = source.EnvironmentVariables,
            Timeout = source.Timeout
        };
    }
}
