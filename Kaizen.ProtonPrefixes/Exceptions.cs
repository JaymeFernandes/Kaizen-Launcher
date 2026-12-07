namespace Kaizen.ProtonPrefixes;

/// <summary>
/// Base exception thrown when an operation on a Proton or Wine prefix fails.
/// </summary>
public class ProtonPrefixException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonPrefixException"/> class.
    /// </summary>
    /// <param name="message">A human-readable description of the error.</param>
    public ProtonPrefixException(string message) : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonPrefixException"/> class with an inner exception.
    /// </summary>
    /// <param name="message">A human-readable description of the error.</param>
    /// <param name="innerException">The underlying cause of the error.</param>
    public ProtonPrefixException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Exception thrown when a Proton installation cannot be found, validated, or inspected.
/// </summary>
public sealed class ProtonInstallationException : ProtonPrefixException
{
    /// <summary>
    /// Gets the Proton path associated with the error, if available.
    /// </summary>
    public string? ProtonPath { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonInstallationException"/> class.
    /// </summary>
    /// <param name="message">A human-readable description of the error.</param>
    /// <param name="protonPath">The invalid or missing Proton directory path.</param>
    public ProtonInstallationException(string message, string? protonPath = null)
        : base(message)
    {
        ProtonPath = protonPath;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonInstallationException"/> class with an inner exception.
    /// </summary>
    /// <param name="message">A human-readable description of the error.</param>
    /// <param name="protonPath">The invalid or missing Proton directory path.</param>
    /// <param name="innerException">The underlying cause of the error.</param>
    public ProtonInstallationException(
        string message,
        string? protonPath,
        Exception innerException)
        : base(message, innerException)
    {
        ProtonPath = protonPath;
    }
}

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

/// <summary>
/// Exception thrown when a destructive operation is attempted on a prefix that currently has active processes.
/// </summary>
public sealed class PrefixInUseException : ProtonPrefixException
{
    /// <summary>
    /// Gets the prefix root path that is currently in use.
    /// </summary>
    public string PrefixPath { get; }

    /// <summary>
    /// Gets the process identifiers currently referencing the prefix.
    /// </summary>
    public IReadOnlyList<int> ActiveProcessIds { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="PrefixInUseException"/> class.
    /// </summary>
    /// <param name="prefixPath">The prefix path in use.</param>
    /// <param name="activeProcessIds">The active PIDs associated with the prefix.</param>
    public PrefixInUseException(string prefixPath, IReadOnlyList<int> activeProcessIds)
        : base($"The prefix '{prefixPath}' is currently in use by {activeProcessIds.Count} process(es).")
    {
        PrefixPath = prefixPath;
        ActiveProcessIds = activeProcessIds;
    }
}
