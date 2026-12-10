// Why: Expresses the strategy used to invoke Proton (Auto-detection, Direct/SLR, or UMU launcher).

namespace Kaizen.ProtonPrefixes.Domain.Enums;

/// <summary>
/// Selects how Proton commands are launched.
/// </summary>
public enum ProtonExecutionBackend
{
    /// <summary>
    /// Automatically uses the Steam Linux Runtime when required and available, or falls back to UMU or direct Proton invocation.
    /// </summary>
    Auto = 0,

    /// <summary>
    /// Invokes Proton's <c>proton</c> script directly (wrapped in Steam Linux Runtime if configured and available).
    /// </summary>
    DirectProton = 1,

    /// <summary>
    /// Invokes Proton through <c>umu-run</c>.
    /// </summary>
    UmuLauncher = 2
}
