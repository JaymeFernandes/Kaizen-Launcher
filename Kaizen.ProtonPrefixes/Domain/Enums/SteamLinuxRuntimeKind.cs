// Why: Identifies Steam Linux Runtime container versions declared in Proton manifests so execution can wrap them properly.

namespace Kaizen.ProtonPrefixes.Domain.Enums;

/// <summary>
/// Identifies the Steam Linux Runtime container required by a Proton compatibility tool.
/// </summary>
public enum SteamLinuxRuntimeKind
{
    /// <summary>
    /// No specific Steam Linux Runtime requirement was declared.
    /// </summary>
    None = 0,

    /// <summary>
    /// Legacy Steam Runtime 1.0 (scout).
    /// </summary>
    Scout = 1,

    /// <summary>
    /// Steam Linux Runtime 2.0 (soldier, AppID 1391110).
    /// </summary>
    Soldier = 2,

    /// <summary>
    /// Steam Linux Runtime 3.0 (sniper, AppID 1628350).
    /// </summary>
    Sniper = 3,

    /// <summary>
    /// Steam Linux Runtime 4.0 (steamrt4, AppID 4183110).
    /// </summary>
    SteamRt4 = 4,

    /// <summary>
    /// Steam Linux Runtime 4.0 ARM64 (steamrt4-arm64, AppID 4185400).
    /// </summary>
    SteamRt4Arm64 = 5,

    /// <summary>
    /// An unrecognized runtime AppID was specified in <c>toolmanifest.vdf</c>.
    /// </summary>
    Unknown = 6
}
