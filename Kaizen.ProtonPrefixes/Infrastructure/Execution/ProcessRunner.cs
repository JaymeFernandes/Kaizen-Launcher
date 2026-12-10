// Why: Implements IProcessRunner by creating System.Diagnostics.Process strictly inside RunAsync with clean cancellation.

using System.Diagnostics;
using Kaizen.ProtonPrefixes.Domain.Abstractions;
using Kaizen.ProtonPrefixes.Domain.Exceptions;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;

namespace Kaizen.ProtonPrefixes.Infrastructure.Execution;

/// <summary>
/// Executes configured OS commands asynchronously, managing process lifecycle, stream redirection, and cancellation.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    /// <summary>
    /// Executes the process described by <paramref name="config"/> asynchronously.
    /// </summary>
    /// <param name="config">The immutable command configuration to execute.</param>
    /// <param name="cancellationToken">Token used to cancel execution and terminate the process tree.</param>
    /// <returns>A <see cref="ProtonProcessResult"/> containing exit code, captured standard output/error, and elapsed duration.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="config"/> is <see langword="null"/>.</exception>
    /// <exception cref="ProtonProcessException">Thrown when the process fails to start or exceeds its configured timeout.</exception>
    /// <exception cref="OperationCanceledException">Thrown when execution is cancelled via <paramref name="cancellationToken"/>.</exception>
    public async Task<ProtonProcessResult> RunAsync(
        CommandConfig config,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        cancellationToken.ThrowIfCancellationRequested();

        // Step 1: Materialize ProcessStartInfo and Process strictly inside RunAsync to avoid resource leaks.
        ProcessStartInfo startInfo = BuildStartInfo(config);
        using var process = new Process { StartInfo = startInfo };
        var stopwatch = Stopwatch.StartNew();

        StartProcess(process, config.FileName);

        // Step 2: Link caller cancellation with optional execution timeout.
        using var timeoutCts = config.Timeout.HasValue ? new CancellationTokenSource(config.Timeout.Value) : null;
        using var linkedCts = timeoutCts is not null
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token)
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        // Step 3: Drain redirected streams concurrently with WaitForExitAsync to prevent pipe deadlocks.
        Task<string> stdoutTask = config.RedirectStandardOutput
            ? process.StandardOutput.ReadToEndAsync(CancellationToken.None)
            : Task.FromResult(string.Empty);

        Task<string> stderrTask = config.RedirectStandardError
            ? process.StandardError.ReadToEndAsync(CancellationToken.None)
            : Task.FromResult(string.Empty);

        try
        {
            await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Step 4: On cancellation or timeout, terminate the entire process tree before propagating.
            await TerminateProcessTreeAsync(process).ConfigureAwait(false);

            string partialStdout = await SafeReadCompletedAsync(stdoutTask).ConfigureAwait(false);
            string partialStderr = await SafeReadCompletedAsync(stderrTask).ConfigureAwait(false);

            if (timeoutCts is not null && timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new ProtonProcessException(
                    $"Process '{config.FileName}' timed out after {config.Timeout!.Value.TotalSeconds:F1}s.",
                    exitCode: null,
                    standardOutput: partialStdout,
                    standardError: partialStderr);
            }

            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }

        string stdout = await stdoutTask.ConfigureAwait(false);
        string stderr = await stderrTask.ConfigureAwait(false);
        stopwatch.Stop();

        return new ProtonProcessResult(
            ExitCode: process.ExitCode,
            StandardOutput: stdout,
            StandardError: stderr,
            Duration: stopwatch.Elapsed,
            Executable: config.FileName,
            Arguments: config.Arguments);
    }

    private static ProcessStartInfo BuildStartInfo(CommandConfig config)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = config.FileName,
            UseShellExecute = false,
            RedirectStandardOutput = config.RedirectStandardOutput,
            RedirectStandardError = config.RedirectStandardError,
            RedirectStandardInput = config.RedirectStandardInput,
            CreateNoWindow = config.CreateNoWindow
        };

        if (!string.IsNullOrWhiteSpace(config.WorkingDirectory) && Directory.Exists(config.WorkingDirectory))
        {
            startInfo.WorkingDirectory = config.WorkingDirectory;
        }

        foreach (string argument in config.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        ApplyEnvironment(startInfo, config);
        return startInfo;
    }

    private static void StartProcess(Process process, string fileName)
    {
        try
        {
            if (!process.Start())
            {
                throw new ProtonProcessException($"Failed to start process '{fileName}'.");
            }
        }
        catch (Exception ex) when (ex is not ProtonProcessException)
        {
            throw new ProtonProcessException($"Unable to start process '{fileName}': {ex.Message}", ex);
        }
    }

    private static void ApplyEnvironment(ProcessStartInfo startInfo, CommandConfig config)
    {
        if (!config.InheritEnvironment)
        {
            // Clear inherited values first so explicit removals (such as WINEARCH or stale DBUS_SESSION_BUS_ADDRESS) take effect cleanly.
            startInfo.Environment.Clear();
        }

        foreach (KeyValuePair<string, string?> entry in config.EnvironmentVariables)
        {
            if (string.IsNullOrEmpty(entry.Key) ||
                entry.Key.Contains('\0') ||
                entry.Key.Contains('='))
            {
                continue;
            }

            if (entry.Value is null)
            {
                if (config.InheritEnvironment)
                {
                    startInfo.Environment.Remove(entry.Key);
                }

                continue;
            }

            if (entry.Value.Contains('\0'))
            {
                continue;
            }

            startInfo.Environment[entry.Key] = entry.Value;
        }
    }

    private static async Task TerminateProcessTreeAsync(Process process)
    {
        try
        {
            if (process.HasExited)
            {
                return;
            }

            int rootPid = process.Id;
            var allDescendants = new HashSet<int>(LinuxProcMonitor.GetDescendantProcessIds(rootPid));

            // 1. Send graceful SIGTERM (descendants then root) so wineserver can flush registry hives.
            foreach (int childPid in allDescendants)
            {
                _ = LinuxSyscalls.TrySendSignal(childPid, LinuxSyscalls.SIGTERM);
            }

            _ = LinuxSyscalls.TrySendSignal(rootPid, LinuxSyscalls.SIGTERM);

            using var graceCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try
            {
                await process.WaitForExitAsync(graceCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            // 2. Escalate to entireProcessTree Kill if the process did not exit within the grace window.
            if (!process.HasExited)
            {
                foreach (int childPid in LinuxProcMonitor.GetDescendantProcessIds(rootPid))
                {
                    allDescendants.Add(childPid);
                }

                process.Kill(entireProcessTree: true);

                using var killWaitCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                try
                {
                    await process.WaitForExitAsync(killWaitCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }

            // 3. Double-check any detached descendants that reparented after SIGTERM.
            foreach (int childPid in allDescendants)
            {
                _ = LinuxSyscalls.TrySendSignal(childPid, LinuxSyscalls.SIGKILL);
            }
        }
        catch (InvalidOperationException)
        {
            // Process already exited / no process associated.
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    private static async Task<string> SafeReadCompletedAsync(Task<string> readTask)
    {
        try
        {
            using var waitCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
            return await readTask.WaitAsync(waitCts.Token).ConfigureAwait(false);
        }
        catch
        {
            return string.Empty;
        }
    }
}
