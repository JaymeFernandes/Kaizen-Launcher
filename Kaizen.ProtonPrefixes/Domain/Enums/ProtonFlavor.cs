// Why: Categorizes discovered Proton builds by origin (Valve, GE-Proton, or custom) for display and diagnostics.

namespace Kaizen.ProtonPrefixes.Domain.Enums;

/// <summary>
/// Classifies the origin or distribution flavor of a Proton installation.
/// </summary>
public enum ProtonFlavor
{
    /// <summary>
    /// Unable to determine a specific Proton flavor.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// Official Valve Proton distributed through Steam (for example, Proton 9.0 or Proton Experimental).
    /// </summary>
    OfficialValve = 1,

    /// <summary>
    /// GloriousEggroll community distribution (GE-Proton).
    /// </summary>
    GeProton = 2,

    /// <summary>
    /// Custom or third-party Proton distribution (for example, CachyOS Proton, UMU-Proton, ProtoSoda, or local builds).
    /// </summary>
    Custom = 3
}
