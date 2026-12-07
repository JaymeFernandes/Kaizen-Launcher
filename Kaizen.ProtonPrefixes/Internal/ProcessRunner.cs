using System.Diagnostics;
using Kaizen.ProtonPrefixes.Models;

namespace Kaizen.ProtonPrefixes.Internal;

internal static class ProcessRunner
{
    private const string SessionBusPrefix = "unix:path=";

    public static async Task<ProtonProcessResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string?> environment,
        string? workingDirectory,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executable);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(environment);

        if (timeout is { } timeoutValue && timeoutValue <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "Process timeout must be positive.");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            CreateNoWindow = true
        };

        if (!string.IsNullOrWhiteSpace(workingDirectory) && Directory.Exists(workingDirectory))
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        ApplyEnvironment(startInfo, environment);

        using var process = new Process { StartInfo = startInfo };
        var stopwatch = Stopwatch.StartNew();

        try
        {
            if (!process.Start())
            {
                throw new ProtonProcessException($"Failed to start process '{executable}'.");
            }
        }
        catch (Exception ex) when (ex is not ProtonProcessException)
        {
            throw new ProtonProcessException($"Unable to start process '{executable}': {ex.Message}", ex);
        }

        using var timeoutCts = timeout.HasValue ? new CancellationTokenSource(timeout.Value) : null;
        using var linkedCts = timeoutCts is not null
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token)
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        Task<string> stderrTask = process.StandardError.ReadToEndAsync(CancellationToken.None);

        try
        {
            await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await TerminateProcessTreeAsync(process).ConfigureAwait(false);

            string partialStdout = await SafeReadCompletedAsync(stdoutTask).ConfigureAwait(false);
            string partialStderr = await SafeReadCompletedAsync(stderrTask).ConfigureAwait(false);

            if (timeoutCts is not null && timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new ProtonProcessException(
                    $"Process '{executable}' timed out after {timeout!.Value.TotalSeconds:F1}s.",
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
            Executable: executable,
            Arguments: arguments.ToArray());
    }

    public static void RemoveMissingSessionBus(IDictionary<string, string?> environment)
    {
        if (!environment.TryGetValue("DBUS_SESSION_BUS_ADDRESS", out string? address) ||
            string.IsNullOrEmpty(address))
        {
            return;
        }

        if (!address.StartsWith(SessionBusPrefix, StringComparison.Ordinal) || address.Contains(';'))
        {
            return;
        }

        string rest = address[SessionBusPrefix.Length..];
        int commaIdx = rest.IndexOf(',');
        string socketPath = commaIdx >= 0 ? rest[..commaIdx] : rest;
        if (!string.IsNullOrEmpty(socketPath) && !File.Exists(socketPath))
        {
            environment.Remove("DBUS_SESSION_BUS_ADDRESS");
        }
    }

    private static void ApplyEnvironment(ProcessStartInfo startInfo, IReadOnlyDictionary<string, string?> environment)
    {
        // Start from explicit dictionary by clearing inherited values first so removals
        // (such as WINEARCH or stale DBUS_SESSION_BUS_ADDRESS) take effect cleanly.
        startInfo.Environment.Clear();
        foreach (KeyValuePair<string, string?> entry in environment)
        {
            if (string.IsNullOrEmpty(entry.Key) ||
                entry.Key.Contains('\0') ||
                entry.Key.Contains('=') ||
                entry.Value is null)
            {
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
            var allDescendants = new HashSet<int>(LinuxNative.GetDescendantProcessIds(rootPid));

            // Graceful SIGTERM first (descendants then root) to let wineserver flush state cleanly.
            foreach (int childPid in allDescendants)
            {
                _ = LinuxNative.TrySendSignal(childPid, LinuxNative.SIGTERM);
            }
            _ = LinuxNative.TrySendSignal(rootPid, LinuxNative.SIGTERM);

            using var graceCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try
            {
                await process.WaitForExitAsync(graceCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            if (!process.HasExited)
            {
                foreach (int childPid in LinuxNative.GetDescendantProcessIds(rootPid))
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

            // Double-check any detached descendants that reparented after SIGTERM.
            foreach (int childPid in allDescendants)
            {
                _ = LinuxNative.TrySendSignal(childPid, LinuxNative.SIGKILL);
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
