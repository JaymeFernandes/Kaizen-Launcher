// Why: Represents the immutable process execution contract passed from Core builders to Infrastructure runners.

using System.Collections.ObjectModel;

namespace Kaizen.ProtonPrefixes.Domain.Models;

/// <summary>
/// Represents an immutable configuration for executing an external OS process.
/// </summary>
public sealed record CommandConfig
{
    private static readonly IReadOnlyDictionary<string, string?> EmptyEnvironment =
        new ReadOnlyDictionary<string, string?>(new Dictionary<string, string?>(StringComparer.Ordinal));

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandConfig"/> record.
    /// </summary>
    /// <param name="fileName">The executable path or command name to start.</param>
    /// <param name="arguments">The command-line arguments passed to the executable.</param>
    /// <param name="workingDirectory">The optional working directory for the process.</param>
    /// <param name="environmentVariables">Optional environment variables to apply to the process.</param>
    /// <param name="inheritEnvironment">Whether the process inherits the parent environment before applying <paramref name="environmentVariables"/>.</param>
    /// <param name="redirectStandardOutput">Whether to redirect and capture standard output.</param>
    /// <param name="redirectStandardError">Whether to redirect and capture standard error.</param>
    /// <param name="redirectStandardInput">Whether to redirect standard input.</param>
    /// <param name="createNoWindow">Whether to start the process without creating a new window.</param>
    /// <param name="timeout">Optional maximum execution duration before timing out.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="fileName"/> is null or whitespace.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="arguments"/> contains a null element.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="timeout"/> is less than or equal to zero.</exception>
    public CommandConfig(
        string fileName,
        IEnumerable<string>? arguments = null,
        string? workingDirectory = null,
        IReadOnlyDictionary<string, string?>? environmentVariables = null,
        bool inheritEnvironment = true,
        bool redirectStandardOutput = true,
        bool redirectStandardError = true,
        bool redirectStandardInput = false,
        bool createNoWindow = true,
        TimeSpan? timeout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        if (timeout is { } timeoutValue && timeoutValue <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "Process timeout must be positive.");
        }

        FileName = fileName;
        Arguments = CopyArguments(arguments);
        WorkingDirectory = workingDirectory;
        EnvironmentVariables = CopyEnvironmentVariables(environmentVariables);
        InheritEnvironment = inheritEnvironment;
        RedirectStandardOutput = redirectStandardOutput;
        RedirectStandardError = redirectStandardError;
        RedirectStandardInput = redirectStandardInput;
        CreateNoWindow = createNoWindow;
        Timeout = timeout;
    }

    /// <summary>
    /// Gets the executable path or command name to start.
    /// </summary>
    public string FileName { get; }

    /// <summary>
    /// Gets the read-only list of arguments passed to the executable.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>
    /// Gets the working directory for the process, or <see langword="null"/> to use the current working directory.
    /// </summary>
    public string? WorkingDirectory { get; }

    /// <summary>
    /// Gets the read-only dictionary of environment variables configured for the process.
    /// </summary>
    public IReadOnlyDictionary<string, string?> EnvironmentVariables { get; }

    /// <summary>
    /// Gets a value indicating whether the process inherits the parent environment before applying <see cref="EnvironmentVariables"/>.
    /// </summary>
    public bool InheritEnvironment { get; }

    /// <summary>
    /// Gets a value indicating whether standard output is redirected and captured.
    /// </summary>
    public bool RedirectStandardOutput { get; }

    /// <summary>
    /// Gets a value indicating whether standard error is redirected and captured.
    /// </summary>
    public bool RedirectStandardError { get; }

    /// <summary>
    /// Gets a value indicating whether standard input is redirected.
    /// </summary>
    public bool RedirectStandardInput { get; }

    /// <summary>
    /// Gets a value indicating whether the process is started without creating a new window.
    /// </summary>
    public bool CreateNoWindow { get; }

    /// <summary>
    /// Gets the optional execution timeout for the process.
    /// </summary>
    public TimeSpan? Timeout { get; }

    private static IReadOnlyList<string> CopyArguments(IEnumerable<string>? arguments)
    {
        if (arguments is null)
        {
            return Array.Empty<string>();
        }

        string[] copied = arguments.ToArray();
        for (int i = 0; i < copied.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(copied[i], nameof(arguments));
        }

        return Array.AsReadOnly(copied);
    }

    private static IReadOnlyDictionary<string, string?> CopyEnvironmentVariables(
        IReadOnlyDictionary<string, string?>? environmentVariables)
    {
        if (environmentVariables is null || environmentVariables.Count == 0)
        {
            return EmptyEnvironment;
        }

        var copy = new Dictionary<string, string?>(environmentVariables.Count, StringComparer.Ordinal);
        foreach (KeyValuePair<string, string?> entry in environmentVariables)
        {
            copy[entry.Key] = entry.Value;
        }

        return new ReadOnlyDictionary<string, string?>(copy);
    }
}
