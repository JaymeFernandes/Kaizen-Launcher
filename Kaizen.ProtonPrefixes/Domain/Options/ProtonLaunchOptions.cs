// Why: Encapsulates per-invocation launch settings (verb, backend, overrides, logging, timeout) as a cloneable record.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;

namespace Kaizen.ProtonPrefixes.Domain.Options;

/// <summary>
/// Options controlling environment setup and process launch inside a Proton prefix.
/// </summary>
public sealed record ProtonLaunchOptions
{
    /// <summary>
    /// Gets the Proton verb used when launching. Defaults to <see cref="ProtonVerb.WaitForExitAndRun"/>.
    /// </summary>
    public ProtonVerb Verb { get; init; } = ProtonVerb.WaitForExitAndRun;

    /// <summary>
    /// Gets the execution backend used to invoke Proton.
    /// </summary>
    public ProtonExecutionBackend ExecutionBackend { get; init; } = ProtonExecutionBackend.Auto;

    /// <summary>
    /// Gets whether to wrap Proton with its required Steam Linux Runtime when available.
    /// </summary>
    public bool UseSteamRuntimeIfAvailable { get; init; } = true;

    /// <summary>
    /// Gets the installation directory of the launched application (<c>STEAM_COMPAT_INSTALL_PATH</c>).
    /// </summary>
    public string? InstallPath { get; init; }

    /// <summary>
    /// Gets the working directory for the launched process.
    /// </summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>
    /// Gets an explicit Steam client installation path (<c>STEAM_COMPAT_CLIENT_INSTALL_PATH</c>).
    /// </summary>
    public string? SteamClientInstallPath { get; init; }

    /// <summary>
    /// Gets an optional UMU game identifier (<c>GAMEID</c> / <c>UMU_ID</c>).
    /// </summary>
    public string? GameId { get; init; }

    /// <summary>
    /// Gets an optional Steam AppID.
    /// </summary>
    public string? SteamAppId { get; init; }

    /// <summary>
    /// Gets an optional UMU store identifier (<c>STORE</c>).
    /// </summary>
    public string? Store { get; init; }

    /// <summary>
    /// Gets the architecture to request when building Wine/Proton environment variables.
    /// </summary>
    public PrefixArchitecture? Architecture { get; init; }

    /// <summary>
    /// Gets whether to enable <c>PROTON_LOG=1</c>.
    /// </summary>
    public bool EnableProtonLog { get; init; }

    /// <summary>
    /// Gets an explicit <c>PROTON_LOG_DIR</c>.
    /// </summary>
    public string? ProtonLogDirectory { get; init; }

    /// <summary>
    /// Gets <c>WINEDLLOVERRIDES</c> entries (semicolon-separated or appended cleanly).
    /// </summary>
    public string? DllOverrides { get; init; }

    /// <summary>
    /// Gets additional environment variables for the process.
    /// </summary>
    public IDictionary<string, string>? EnvironmentVariables { get; init; }

    /// <summary>
    /// Gets an optional timeout for the launched process.
    /// </summary>
    public TimeSpan? Timeout { get; init; }

    /// <summary>
    /// Gets an optional Steam-style launch template string supporting <c>%command%</c> substitution,
    /// leading <c>KEY=VALUE</c> environment variables, or plain extra arguments appended to the launched command.
    /// </summary>
    public string? LaunchCommandTemplate { get; init; }

    /// <summary>
    /// Gets an optional transformation applied to the built <see cref="CommandConfig"/> before execution,
    /// allowing custom sandbox wrapping or command overrides without coupling Domain to Infrastructure.
    /// </summary>
    public Func<CommandConfig, CommandConfig>? TransformCommand { get; init; }
}
