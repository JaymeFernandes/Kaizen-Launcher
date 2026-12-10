// Why: Classifies the directory layout conventions used by Steam Proton, UMU, and standalone Wine prefixes.

namespace Kaizen.ProtonPrefixes.Domain.Enums;

/// <summary>
/// Describes the directory structure detected for a Proton or Wine prefix.
/// </summary>
public enum PrefixLayoutKind
{
    /// <summary>
    /// The directory does not match any recognized Proton or Wine prefix structure.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// Standard Proton compatdata layout where metadata (<c>version</c>, <c>config_info</c>, <c>tracked_files</c>)
    /// resides in the root directory and the Wine prefix resides inside the <c>pfx/</c> subdirectory.
    /// </summary>
    ProtonCompatData = 1,

    /// <summary>
    /// UMU-style symlinked layout where <c>pfx</c> is a symbolic link pointing to the root directory (<c>.</c>).
    /// </summary>
    SymlinkedProton = 2,

    /// <summary>
    /// Traditional Wine prefix where <c>drive_c/</c> and registry hives reside directly in the root directory.
    /// </summary>
    TraditionalWine = 3
}
