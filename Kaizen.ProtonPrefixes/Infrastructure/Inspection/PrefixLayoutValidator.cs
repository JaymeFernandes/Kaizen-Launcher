// Why: Enforces structural integrity and prevents symlink escape attacks on prefix directories.

using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;

namespace Kaizen.ProtonPrefixes.Infrastructure.Inspection;

/// <summary>
/// Validates prefix layouts against missing directories, broken symlinks, and path escapes.
/// </summary>
internal static class PrefixLayoutValidator
{
    public static bool Validate(ProtonPrefixLayout layout, out string? error)
    {
        if (layout.RootPath == "/" || layout.WinePrefixPath == "/")
        {
            error = "Prefix path cannot be the filesystem root.";
            return false;
        }

        if (!Directory.Exists(layout.RootPath))
        {
            error = $"Prefix root directory does not exist: {layout.RootPath}";
            return false;
        }

        if (layout.LayoutKind == PrefixLayoutKind.Unknown)
        {
            error = $"Directory does not contain a recognized Proton or Wine prefix structure: {layout.RootPath}";
            return false;
        }

        string resolvedRoot = LinuxPathUtilities.ResolvePathFollowingSymlinks(layout.RootPath);

        // Step 1: For Proton compatdata, verify pfx exists and does not symlink outside RootPath.
        if (layout.LayoutKind == PrefixLayoutKind.ProtonCompatData)
        {
            var pfxInfo = new DirectoryInfo(layout.WinePrefixPath);
            if (!pfxInfo.Exists)
            {
                error = $"Missing 'pfx' directory at: {layout.WinePrefixPath}";
                return false;
            }

            if (pfxInfo.LinkTarget is not null)
            {
                string resolvedPfx = LinuxPathUtilities.ResolvePathFollowingSymlinks(layout.WinePrefixPath);
                if (!IsPathInsideOrEqual(resolvedPfx, resolvedRoot))
                {
                    error = $"The 'pfx' symlink escapes the prefix root directory: {resolvedPfx}";
                    return false;
                }
            }
        }

        // Step 2: Verify drive_c exists and cannot escape WinePrefixPath via symlink.
        if (!Directory.Exists(layout.DriveCPath))
        {
            error = $"Missing 'drive_c' directory at: {layout.DriveCPath}";
            return false;
        }

        var driveCInfo = new DirectoryInfo(layout.DriveCPath);
        if (driveCInfo.LinkTarget is not null)
        {
            string resolvedWinePrefix = LinuxPathUtilities.ResolvePathFollowingSymlinks(layout.WinePrefixPath);
            string resolvedDriveC = LinuxPathUtilities.ResolvePathFollowingSymlinks(layout.DriveCPath);
            if (!IsPathInsideOrEqual(resolvedDriveC, resolvedWinePrefix))
            {
                error = $"The 'drive_c' symlink escapes the prefix directory: {resolvedDriveC}";
                return false;
            }
        }

        error = null;
        return true;
    }

    public static bool IsInitialized(ProtonPrefixLayout layout)
    {
        if (!Validate(layout, out _))
        {
            return false;
        }

        if (!File.Exists(layout.SystemRegistryPath) ||
            !File.Exists(layout.UserRegistryPath) ||
            !File.Exists(layout.Kernel32Path))
        {
            return false;
        }

        // Verify dosdevices/c: exists as a directory or symlink.
        string dosDeviceC = Path.Combine(layout.DosDevicesPath, "c:");
        return Directory.Exists(dosDeviceC) || new DirectoryInfo(dosDeviceC).LinkTarget is not null;
    }

    private static bool IsPathInsideOrEqual(string candidate, string root)
    {
        if (string.Equals(candidate, root, StringComparison.Ordinal))
        {
            return true;
        }

        string prefix = root.EndsWith('/') ? root : root + "/";
        return candidate.StartsWith(prefix, StringComparison.Ordinal);
    }
}
