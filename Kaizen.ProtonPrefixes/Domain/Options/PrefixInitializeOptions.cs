// Why: Groups initialization parameters for creating or upgrading a Proton prefix cleanly via object initializers.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;

namespace Kaizen.ProtonPrefixes.Domain.Options;

/// <summary>
/// Options controlling how a Proton prefix is initialized or updated.
/// </summary>
public sealed record PrefixInitializeOptions
{
    /// <summary>
    /// Gets an explicit Proton installation to use for initialization, overriding the prefix's configured installation.
    /// </summary>
    public ProtonInstallation? Proton { get; init; }

    /// <summary>
    /// Gets an explicit Proton path to use for initialization if <see cref="Proton"/> is not set.
    /// </summary>
    public string? ProtonPath { get; init; }

    /// <summary>
    /// Gets the execution backend used to invoke Proton. Defaults to <see cref="ProtonExecutionBackend.Auto"/>.
    /// </summary>
    public ProtonExecutionBackend ExecutionBackend { get; init; } = ProtonExecutionBackend.Auto;

    /// <summary>
    /// Gets a value indicating whether to wrap Proton with its required Steam Linux Runtime when available.
    /// </summary>
    public bool UseSteamRuntimeIfAvailable { get; init; } = true;

    /// <summary>
    /// Gets an explicit Steam client installation path for <c>STEAM_COMPAT_CLIENT_INSTALL_PATH</c>.
    /// </summary>
    public string? SteamClientInstallPath { get; init; }

    /// <summary>
    /// Gets an optional UMU game identifier (for example, <c>umu-default</c>).
    /// </summary>
    public string? GameId { get; init; }

    /// <summary>
    /// Gets an optional Steam AppID to expose via <c>SteamAppId</c> and <c>SteamGameId</c>.
    /// </summary>
    public string? SteamAppId { get; init; }

    /// <summary>
    /// Gets an optional UMU store identifier (for example, <c>none</c>, <c>egs</c>, <c>gog</c>).
    /// </summary>
    public string? Store { get; init; }

    /// <summary>
    /// Gets whether to set <c>PROTON_USE_WOW64=1</c> during initialization.
    /// </summary>
    public bool? UseWow64 { get; init; }

    /// <summary>
    /// Gets additional environment variables applied to the initialization process.
    /// </summary>
    public IDictionary<string, string>? EnvironmentVariables { get; init; }

    /// <summary>
    /// Gets an optional timeout for the initialization process.
    /// </summary>
    public TimeSpan? Timeout { get; init; }
}
