// Why: Strongly types the CLI verbs accepted by Valve's proton entry script so Core never passes raw unvalidated verbs.

namespace Kaizen.ProtonPrefixes.Domain.Enums;

/// <summary>
/// Standard Proton CLI verbs supported by Valve's <c>proton</c> entry script.
/// </summary>
public enum ProtonVerb
{
    /// <summary>
    /// Initializes/updates the prefix if needed and launches the target executable.
    /// </summary>
    Run = 0,

    /// <summary>
    /// Waits for any running <c>wineserver</c> to exit, updates the prefix if needed, and runs the target executable.
    /// </summary>
    WaitForExitAndRun = 1,

    /// <summary>
    /// Runs a command directly inside the existing prefix without running Proton's prefix setup/update pass.
    /// </summary>
    RunInPrefix = 2,

    /// <summary>
    /// Removes Proton-tracked files and <c>version</c> from the compatdata directory while keeping user data.
    /// </summary>
    DestroyPrefix = 3,

    /// <summary>
    /// Converts a Linux host path into a Windows-compatible path inside the prefix (<c>winepath -w</c>).
    /// </summary>
    GetCompatPath = 4,

    /// <summary>
    /// Converts a Windows path inside the prefix into a Linux host path (<c>winepath</c>).
    /// </summary>
    GetNativePath = 5
}
