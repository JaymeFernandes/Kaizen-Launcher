namespace Kaizen.ProtonPrefixes.Execution;

/// <summary>
/// Fluent builder for constructing and editing <see cref="CommandConfig"/> instances before execution.
/// </summary>
public sealed class CommandBuilder
{
    private readonly List<string> _arguments = [];
    private readonly Dictionary<string, string?> _environmentVariables = new(StringComparer.Ordinal);

    private string? _fileName;
    private string? _workingDirectory;
    private bool _inheritEnvironment = true;
    private bool _redirectStandardOutput = true;
    private bool _redirectStandardError = true;
    private bool _redirectStandardInput;
    private bool _createNoWindow = true;
    private TimeSpan? _timeout;

    /// <summary>
    /// Initializes a new empty <see cref="CommandBuilder"/> instance.
    /// </summary>
    public CommandBuilder()
    {
    }

    /// <summary>
    /// Initializes a new <see cref="CommandBuilder"/> pre-populated from an existing <see cref="CommandConfig"/>.
    /// </summary>
    /// <param name="config">The existing command configuration to copy.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="config"/> is <see langword="null"/>.</exception>
    public CommandBuilder(CommandConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        _fileName = config.FileName;
        _arguments.AddRange(config.Arguments);
        _workingDirectory = config.WorkingDirectory;
        foreach (KeyValuePair<string, string?> entry in config.EnvironmentVariables)
        {
            _environmentVariables[entry.Key] = entry.Value;
        }

        _inheritEnvironment = config.InheritEnvironment;
        _redirectStandardOutput = config.RedirectStandardOutput;
        _redirectStandardError = config.RedirectStandardError;
        _redirectStandardInput = config.RedirectStandardInput;
        _createNoWindow = config.CreateNoWindow;
        _timeout = config.Timeout;
    }

    /// <summary>
    /// Sets the executable path or command name to run.
    /// </summary>
    /// <param name="fileName">The executable path or command name.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="fileName"/> is null or whitespace.</exception>
    public CommandBuilder WithFileName(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        _fileName = fileName;
        return this;
    }

    /// <summary>
    /// Replaces the current argument list with the specified arguments.
    /// </summary>
    /// <param name="arguments">The arguments to pass to the executable.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="arguments"/> or any element is <see langword="null"/>.</exception>
    public CommandBuilder WithArguments(params string[] arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return WithArguments((IEnumerable<string>)arguments);
    }

    /// <summary>
    /// Replaces the current argument list with the specified sequence of arguments.
    /// </summary>
    /// <param name="arguments">The arguments to pass to the executable.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="arguments"/> or any element is <see langword="null"/>.</exception>
    public CommandBuilder WithArguments(IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        _arguments.Clear();
        return AddArguments(arguments);
    }

    /// <summary>
    /// Appends a single argument to the command's argument list.
    /// </summary>
    /// <param name="argument">The argument to append.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="argument"/> is <see langword="null"/>.</exception>
    public CommandBuilder AddArgument(string argument)
    {
        ArgumentNullException.ThrowIfNull(argument);
        _arguments.Add(argument);
        return this;
    }

    /// <summary>
    /// Appends multiple arguments to the command's argument list.
    /// </summary>
    /// <param name="arguments">The arguments to append.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="arguments"/> or any element is <see langword="null"/>.</exception>
    public CommandBuilder AddArguments(params string[] arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return AddArguments((IEnumerable<string>)arguments);
    }

    /// <summary>
    /// Appends a sequence of arguments to the command's argument list.
    /// </summary>
    /// <param name="arguments">The arguments to append.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="arguments"/> or any element is <see langword="null"/>.</exception>
    public CommandBuilder AddArguments(IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        foreach (string argument in arguments)
        {
            ArgumentNullException.ThrowIfNull(argument, nameof(arguments));
            _arguments.Add(argument);
        }

        return this;
    }

    /// <summary>
    /// Clears all arguments currently configured on this builder.
    /// </summary>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    public CommandBuilder ClearArguments()
    {
        _arguments.Clear();
        return this;
    }

    /// <summary>
    /// Sets the working directory for the process.
    /// </summary>
    /// <param name="workingDirectory">The working directory path, or <see langword="null"/> to clear it.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    public CommandBuilder WithWorkingDirectory(string? workingDirectory)
    {
        _workingDirectory = workingDirectory;
        return this;
    }

    /// <summary>
    /// Sets or updates a single environment variable for the process.
    /// </summary>
    /// <param name="key">The environment variable name.</param>
    /// <param name="value">The value to set, or <see langword="null"/> to unset/remove it when inheriting environment.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="key"/> is null or empty.</exception>
    public CommandBuilder WithEnvironmentVariable(string key, string? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        _environmentVariables[key] = value;
        return this;
    }

    /// <summary>
    /// Replaces the configured environment variables with the specified dictionary.
    /// </summary>
    /// <param name="environmentVariables">The environment variables to set.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="environmentVariables"/> is <see langword="null"/>.</exception>
    public CommandBuilder WithEnvironmentVariables(IReadOnlyDictionary<string, string?> environmentVariables)
    {
        ArgumentNullException.ThrowIfNull(environmentVariables);
        _environmentVariables.Clear();
        return AddEnvironmentVariables(environmentVariables);
    }

    /// <summary>
    /// Merges the specified environment variables into the current configuration, overwriting matching keys.
    /// </summary>
    /// <param name="environmentVariables">The environment variables to add or update.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="environmentVariables"/> is <see langword="null"/>.</exception>
    public CommandBuilder AddEnvironmentVariables(IReadOnlyDictionary<string, string?> environmentVariables)
    {
        ArgumentNullException.ThrowIfNull(environmentVariables);
        foreach (KeyValuePair<string, string?> entry in environmentVariables)
        {
            _environmentVariables[entry.Key] = entry.Value;
        }

        return this;
    }

    /// <summary>
    /// Removes an environment variable entry from the builder's configured map.
    /// </summary>
    /// <param name="key">The environment variable name to remove.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="key"/> is null or empty.</exception>
    public CommandBuilder RemoveEnvironmentVariable(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        _environmentVariables.Remove(key);
        return this;
    }

    /// <summary>
    /// Clears all environment variables configured on this builder.
    /// </summary>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    public CommandBuilder ClearEnvironmentVariables()
    {
        _environmentVariables.Clear();
        return this;
    }

    /// <summary>
    /// Controls whether the started process inherits the current process environment before applying configured variables.
    /// </summary>
    /// <param name="inheritEnvironment">When <see langword="true"/>, inherits parent environment variables; when <see langword="false"/>, starts from a clean environment.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    public CommandBuilder WithInheritEnvironment(bool inheritEnvironment = true)
    {
        _inheritEnvironment = inheritEnvironment;
        return this;
    }

    /// <summary>
    /// Configures whether standard output is redirected and captured.
    /// </summary>
    /// <param name="redirect"><see langword="true"/> to capture standard output; otherwise <see langword="false"/>.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    public CommandBuilder WithStandardOutputRedirect(bool redirect = true)
    {
        _redirectStandardOutput = redirect;
        return this;
    }

    /// <summary>
    /// Configures whether standard error is redirected and captured.
    /// </summary>
    /// <param name="redirect"><see langword="true"/> to capture standard error; otherwise <see langword="false"/>.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    public CommandBuilder WithStandardErrorRedirect(bool redirect = true)
    {
        _redirectStandardError = redirect;
        return this;
    }

    /// <summary>
    /// Configures whether standard input is redirected.
    /// </summary>
    /// <param name="redirect"><see langword="true"/> to redirect standard input; otherwise <see langword="false"/>.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    public CommandBuilder WithStandardInputRedirect(bool redirect = false)
    {
        _redirectStandardInput = redirect;
        return this;
    }

    /// <summary>
    /// Configures whether the process is started without creating a new window.
    /// </summary>
    /// <param name="createNoWindow"><see langword="true"/> to suppress creating a window; otherwise <see langword="false"/>.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    public CommandBuilder WithCreateNoWindow(bool createNoWindow = true)
    {
        _createNoWindow = createNoWindow;
        return this;
    }

    /// <summary>
    /// Sets an optional timeout after which the running process will be terminated.
    /// </summary>
    /// <param name="timeout">A positive <see cref="TimeSpan"/>, or <see langword="null"/> for no timeout.</param>
    /// <returns>The current <see cref="CommandBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="timeout"/> is less than or equal to zero.</exception>
    public CommandBuilder WithTimeout(TimeSpan? timeout)
    {
        if (timeout is { } timeoutValue && timeoutValue <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "Process timeout must be positive.");
        }

        _timeout = timeout;
        return this;
    }

    /// <summary>
    /// Builds an immutable <see cref="CommandConfig"/> from the current builder state.
    /// </summary>
    /// <returns>A new immutable <see cref="CommandConfig"/> instance.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <see cref="WithFileName"/> has not been called.</exception>
    public CommandConfig Build()
    {
        if (string.IsNullOrWhiteSpace(_fileName))
        {
            throw new InvalidOperationException("Cannot build a CommandConfig without a FileName.");
        }

        return new CommandConfig(
            fileName: _fileName,
            arguments: _arguments,
            workingDirectory: _workingDirectory,
            environmentVariables: _environmentVariables,
            inheritEnvironment: _inheritEnvironment,
            redirectStandardOutput: _redirectStandardOutput,
            redirectStandardError: _redirectStandardError,
            redirectStandardInput: _redirectStandardInput,
            createNoWindow: _createNoWindow,
            timeout: _timeout);
    }
}
