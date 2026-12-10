// Why: Captures process-level failure details (exit code, stdout, stderr) without leaking System.Diagnostics types into callers.

namespace Kaizen.ProtonPrefixes.Domain.Exceptions;

/// <summary>
/// Exception thrown when a Proton or Wine tool process fails or terminates abnormally.
/// </summary>
public sealed class ProtonProcessException : ProtonPrefixException
{
    /// <summary>
    /// Gets the process exit code, if the process exited before throwing.
    /// </summary>
    public int? ExitCode { get; }

    /// <summary>
    /// Gets the captured standard output from the process, if any.
    /// </summary>
    public string StandardOutput { get; }

    /// <summary>
    /// Gets the captured standard error from the process, if any.
    /// </summary>
    public string StandardError { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonProcessException"/> class.
    /// </summary>
    /// <param name="message">A human-readable description of the error.</param>
    /// <param name="exitCode">The exit code returned by the process.</param>
    /// <param name="standardOutput">Captured standard output.</param>
    /// <param name="standardError">Captured standard error.</param>
    public ProtonProcessException(
        string message,
        int? exitCode = null,
        string standardOutput = "",
        string standardError = "")
        : base(message)
    {
        ExitCode = exitCode;
        StandardOutput = standardOutput;
        StandardError = standardError;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonProcessException"/> class with an inner exception.
    /// </summary>
    /// <param name="message">A human-readable description of the error.</param>
    /// <param name="innerException">The underlying exception.</param>
    /// <param name="exitCode">The exit code returned by the process, if available.</param>
    /// <param name="standardOutput">Captured standard output.</param>
    /// <param name="standardError">Captured standard error.</param>
    public ProtonProcessException(
        string message,
        Exception innerException,
        int? exitCode = null,
        string standardOutput = "",
        string standardError = "")
        : base(message, innerException)
    {
        ExitCode = exitCode;
        StandardOutput = standardOutput;
        StandardError = standardError;
    }
}
