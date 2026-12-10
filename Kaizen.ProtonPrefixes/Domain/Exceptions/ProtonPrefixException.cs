// Why: Provides the common base exception type so callers can catch all prefix-related domain failures uniformly.

namespace Kaizen.ProtonPrefixes.Domain.Exceptions;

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
