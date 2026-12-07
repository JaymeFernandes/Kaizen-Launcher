namespace Kaizen.ProtonPrefixes.Models.Options;

/// <summary>
/// Options controlling environment setup and process launch inside a Proton prefix.
/// </summary>
public class ProtonLaunchOptions
{
    /// <summary>
    /// Gets or sets the Proton verb used when launching. Defaults to <see cref="ProtonVerb.WaitForExitAndRun"/>.
    /// </summary>
    public ProtonVerb Verb { get; set; } = ProtonVerb.WaitForExitAndRun;

    /// <summary>
    /// Gets or sets the execution backend used to invoke Proton.
    /// </summary>
    public ProtonExecutionBackend ExecutionBackend { get; set; } = ProtonExecutionBackend.Auto;

    /// <summary>
    /// Gets or sets whether to wrap Proton with its required Steam Linux Runtime when available.
    /// </summary>
    public bool UseSteamRuntimeIfAvailable { get; set; } = true;

    /// <summary>
    /// Gets or sets the installation directory of the launched application (<c>STEAM_COMPAT_INSTALL_PATH</c>).
    /// </summary>
    public string? InstallPath { get; set; }

    /// <summary>
    /// Gets or sets the working directory for the launched process.
    /// </summary>
    public string? WorkingDirectory { get; set; }

    /// <summary>
    /// Gets or sets an explicit Steam client installation path (<c>STEAM_COMPAT_CLIENT_INSTALL_PATH</c>).
    /// </summary>
    public string? SteamClientInstallPath { get; set; }

    /// <summary>
    /// Gets or sets an optional UMU game identifier (<c>GAMEID</c> / <c>UMU_ID</c>).
    /// </summary>
    public string? GameId { get; set; }

    /// <summary>
    /// Gets or sets an optional Steam AppID.
    /// </summary>
    public string? SteamAppId { get; set; }

    /// <summary>
    /// Gets or sets an optional UMU store identifier (<c>STORE</c>).
    /// </summary>
    public string? Store { get; set; }

    /// <summary>
    /// Gets or sets the architecture to request when building Wine/Proton environment variables.
    /// </summary>
    public PrefixArchitecture? Architecture { get; set; }

    /// <summary>
    /// Gets or sets whether to enable <c>PROTON_LOG=1</c>.
    /// </summary>
    public bool EnableProtonLog { get; set; }

    /// <summary>
    /// Gets or sets an explicit <c>PROTON_LOG_DIR</c>.
    /// </summary>
    public string? ProtonLogDirectory { get; set; }

    /// <summary>
    /// Gets or sets <c>WINEDLLOVERRIDES</c> entries (semicolon-separated or appended cleanly).
    /// </summary>
    public string? DllOverrides { get; set; }

    /// <summary>
    /// Gets or sets additional environment variables for the process.
    /// </summary>
    public IDictionary<string, string>? EnvironmentVariables { get; set; }

    /// <summary>
    /// Gets or sets an optional timeout for the launched process.
    /// </summary>
    public TimeSpan? Timeout { get; set; }
}
