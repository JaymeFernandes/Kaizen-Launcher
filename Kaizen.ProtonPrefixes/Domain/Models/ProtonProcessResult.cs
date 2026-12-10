// Why: Encapsulates the outcome of an executed OS process (exit code, stdout/stderr, duration) cleanly.

namespace Kaizen.ProtonPrefixes.Domain.Models;

/// <summary>
/// Represents the result of executing a Proton or Wine process.
/// </summary>
/// <param name="ExitCode">The process exit code.</param>
/// <param name="StandardOutput">Captured standard output.</param>
/// <param name="StandardError">Captured standard error.</param>
/// <param name="Duration">Elapsed execution time.</param>
/// <param name="Executable">The executable file path that was started.</param>
/// <param name="Arguments">The arguments passed to the executable.</param>
public sealed record ProtonProcessResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    TimeSpan Duration,
    string Executable,
    IReadOnlyList<string> Arguments)
{
    /// <summary>
    /// Gets a value indicating whether the process completed with exit code zero.
    /// </summary>
    public bool Success => ExitCode == 0;
}
