// Why: Isolates low-level Linux libc P/Invoke calls (signals and ext4/btrfs casefolding) from Core business logic.

using System.Runtime.InteropServices;

namespace Kaizen.ProtonPrefixes.Infrastructure.Linux;

/// <summary>
/// Provides native Linux syscall wrappers for directory casefolding and POSIX process signaling.
/// </summary>
internal static partial class LinuxSyscalls
{
    private const int O_RDONLY = 0;
    private const int O_DIRECTORY = 0x10000;
    private const int O_CLOEXEC = 0x80000;
    private const ulong FS_IOC_GETFLAGS = 0x80086601;
    private const ulong FS_IOC_SETFLAGS = 0x40086602;
    private const uint FS_CASEFOLD_FL = 0x40000000;

    public const int SIGTERM = 15;
    public const int SIGKILL = 9;

    [LibraryImport("libc", EntryPoint = "open", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int Open(string pathname, int flags);

    [LibraryImport("libc", EntryPoint = "close", SetLastError = true)]
    private static partial int Close(int fd);

    [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    private static partial int Ioctl(int fd, nuint request, ref uint argp);

    [LibraryImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static partial int Kill(int pid, int sig);

    /// <summary>
    /// Attempts to enable the Linux <c>FS_CASEFOLD_FL</c> inode flag on an empty directory.
    /// </summary>
    public static bool TryEnableCasefold(string directoryPath)
    {
        if (!OperatingSystem.IsLinux() || string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
        {
            return false;
        }

        // Casefolding can only be enabled on an empty directory in Linux filesystems.
        try
        {
            using var enumerator = Directory.EnumerateFileSystemEntries(directoryPath).GetEnumerator();
            if (enumerator.MoveNext())
            {
                return false;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        int fd = Open(directoryPath, O_RDONLY | O_DIRECTORY | O_CLOEXEC);
        if (fd < 0)
        {
            return false;
        }

        try
        {
            uint flags = 0;
            if (Ioctl(fd, (nuint)FS_IOC_GETFLAGS, ref flags) != 0)
            {
                return false;
            }

            if ((flags & FS_CASEFOLD_FL) != 0)
            {
                return true;
            }

            flags |= FS_CASEFOLD_FL;
            return Ioctl(fd, (nuint)FS_IOC_SETFLAGS, ref flags) == 0;
        }
        finally
        {
            _ = Close(fd);
        }
    }

    /// <summary>
    /// Sends a POSIX signal to the specified process ID.
    /// </summary>
    public static bool TrySendSignal(int pid, int signal)
    {
        if (!OperatingSystem.IsLinux() || pid <= 0)
        {
            return false;
        }

        return Kill(pid, signal) == 0;
    }
}
