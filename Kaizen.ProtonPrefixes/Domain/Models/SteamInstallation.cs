// Why: Represents a discovered Steam installation and its libraries/runtimes without tying callers to VDF files.

using Kaizen.ProtonPrefixes.Domain.Enums;

namespace Kaizen.ProtonPrefixes.Domain.Models;

/// <summary>
/// Represents a discovered Steam client installation on Linux.
/// </summary>
/// <param name="RootPath">The resolved root directory of the Steam installation.</param>
/// <param name="IsFlatpak">Whether this installation belongs to Flatpak Steam.</param>
/// <param name="SteamAppsPath">Path to <c>steamapps</c>, if present.</param>
/// <param name="CompatibilityToolsPath">Path to <c>compatibilitytools.d</c>, if present.</param>
/// <param name="LibraryPaths">All discovered Steam library roots (including entries from <c>libraryfolders.vdf</c>).</param>
/// <param name="Runtimes">Steam Linux Runtimes found under this Steam installation.</param>
public sealed record SteamInstallation(
    string RootPath,
    bool IsFlatpak,
    string? SteamAppsPath,
    string? CompatibilityToolsPath,
    IReadOnlyList<string> LibraryPaths,
    IReadOnlyDictionary<SteamLinuxRuntimeKind, SteamRuntimeInstallation> Runtimes);
