// Why: Centralizes all resolved filesystem paths inside a prefix so Core never constructs internal Wine/Proton paths ad-hoc.

using Kaizen.ProtonPrefixes.Domain.Enums;

namespace Kaizen.ProtonPrefixes.Domain.Models;

/// <summary>
/// Describes the resolved internal filesystem paths of a Proton or Wine prefix.
/// </summary>
/// <param name="LayoutKind">The detected prefix layout kind.</param>
/// <param name="RootPath">The root directory of the prefix (compatdata root for Proton prefixes).</param>
/// <param name="WinePrefixPath">The actual Wine prefix directory (<c>pfx/</c> for compatdata, or <paramref name="RootPath"/>).</param>
/// <param name="DriveCPath">The <c>drive_c</c> directory inside <paramref name="WinePrefixPath"/>.</param>
/// <param name="DosDevicesPath">The <c>dosdevices</c> directory inside <paramref name="WinePrefixPath"/>.</param>
/// <param name="UsersPath">The <c>drive_c/users</c> directory inside <paramref name="WinePrefixPath"/>.</param>
/// <param name="SystemRegistryPath">Path to <c>system.reg</c>.</param>
/// <param name="UserRegistryPath">Path to <c>user.reg</c>.</param>
/// <param name="UserDefRegistryPath">Path to <c>userdef.reg</c>.</param>
/// <param name="Kernel32Path">Path to <c>drive_c/windows/system32/kernel32.dll</c>.</param>
/// <param name="VersionFilePath">Path to Proton's <c>version</c> file in <paramref name="RootPath"/>.</param>
/// <param name="ConfigInfoPath">Path to Proton's <c>config_info</c> file in <paramref name="RootPath"/>.</param>
/// <param name="TrackedFilesPath">Path to Proton's <c>tracked_files</c> file in <paramref name="RootPath"/>.</param>
/// <param name="CreationSyncGuardPath">Path to Proton's <c>creation_sync_guard</c> marker inside <paramref name="WinePrefixPath"/>.</param>
/// <param name="LockFilePath">Path to Proton's <c>pfx.lock</c> file in <paramref name="RootPath"/>.</param>
/// <param name="ShaderCachePath">Path to the <c>shadercache</c> directory in <paramref name="RootPath"/>.</param>
public sealed record ProtonPrefixLayout(
    PrefixLayoutKind LayoutKind,
    string RootPath,
    string WinePrefixPath,
    string DriveCPath,
    string DosDevicesPath,
    string UsersPath,
    string SystemRegistryPath,
    string UserRegistryPath,
    string UserDefRegistryPath,
    string Kernel32Path,
    string VersionFilePath,
    string ConfigInfoPath,
    string TrackedFilesPath,
    string CreationSyncGuardPath,
    string LockFilePath,
    string ShaderCachePath);
