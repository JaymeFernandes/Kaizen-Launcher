// Why: Defines the execution port so Core orchestrates commands without depending directly on System.Diagnostics.Process.

using Kaizen.ProtonPrefixes.Domain.Models;

namespace Kaizen.ProtonPrefixes.Domain.Abstractions;

/// <summary>
/// Defines a service capable of executing configured OS commands asynchronously.
/// </summary>
public interface IProcessRunner
{
    /// <summary>
    /// Executes the process described by <paramref name="config"/> asynchronously.
    /// </summary>
    /// <param name="config">The immutable command configuration to run.</param>
    /// <param name="cancellationToken">Token used to cancel execution and terminate the spawned process tree.</param>
    /// <returns>A <see cref="ProtonProcessResult"/> containing exit code, captured outputs, and timing metadata.</returns>
    Task<ProtonProcessResult> RunAsync(CommandConfig config, CancellationToken cancellationToken = default);
}
