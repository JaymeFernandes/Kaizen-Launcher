// Why: Represents domain errors raised when a Proton compatibility tool cannot be located, parsed, or validated.

namespace Kaizen.ProtonPrefixes.Domain.Exceptions;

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
