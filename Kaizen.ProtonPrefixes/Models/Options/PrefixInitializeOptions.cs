namespace Kaizen.ProtonPrefixes.Models.Options;

/// <summary>
/// Options controlling how a Proton prefix is initialized or updated.
/// </summary>
public sealed class PrefixInitializeOptions
{
    /// <summary>
    /// Gets or sets an explicit Proton installation to use for initialization, overriding the prefix's configured installation.
    /// </summary>
    public ProtonInstallation? Proton { get; set; }

    /// <summary>
    /// Gets or sets an explicit Proton path to use for initialization if <see cref="Proton"/> is not set.
    /// </summary>
    public string? ProtonPath { get; set; }

    /// <summary>
    /// Gets or sets the execution backend used to invoke Proton. Defaults to <see cref="ProtonExecutionBackend.Auto"/>.
    /// </summary>
    public ProtonExecutionBackend ExecutionBackend { get; set; } = ProtonExecutionBackend.Auto;

    /// <summary>
    /// Gets or sets a value indicating whether to wrap Proton with its required Steam Linux Runtime when available.
    /// </summary>
    public bool UseSteamRuntimeIfAvailable { get; set; } = true;

    /// <summary>
    /// Gets or sets an explicit Steam client installation path for <c>STEAM_COMPAT_CLIENT_INSTALL_PATH</c>.
    /// </summary>
    public string? SteamClientInstallPath { get; set; }

    /// <summary>
    /// Gets or sets an optional UMU game identifier (for example, <c>umu-default</c>).
    /// </summary>
    public string? GameId { get; set; }

    /// <summary>
    /// Gets or sets an optional Steam AppID to expose via <c>SteamAppId</c> and <c>SteamGameId</c>.
    /// </summary>
    public string? SteamAppId { get; set; }

    /// <summary>
    /// Gets or sets an optional UMU store identifier (for example, <c>none</c>, <c>egs</c>, <c>gog</c>).
    /// </summary>
    public string? Store { get; set; }

    /// <summary>
    /// Gets or sets whether to set <c>PROTON_USE_WOW64=1</c> during initialization.
    /// </summary>
    public bool? UseWow64 { get; set; }

    /// <summary>
    /// Gets or sets additional environment variables applied to the initialization process.
    /// </summary>
    public IDictionary<string, string>? EnvironmentVariables { get; set; }

    /// <summary>
    /// Gets or sets an optional timeout for the initialization process.
    /// </summary>
    public TimeSpan? Timeout { get; set; }
}
