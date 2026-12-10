// Why: Represents a Steam Linux Runtime container installation needed to wrap official or SLR-dependent Proton builds.

using Kaizen.ProtonPrefixes.Domain.Enums;

namespace Kaizen.ProtonPrefixes.Domain.Models;

/// <summary>
/// Represents a discovered Steam Linux Runtime installation.
/// </summary>
/// <param name="Kind">The runtime kind.</param>
/// <param name="AppId">The Steam AppID associated with the runtime, if known.</param>
/// <param name="RootPath">The absolute root directory of the runtime.</param>
/// <param name="EntryPointPath">The executable entry point (for example, <c>_v2-entry-point</c> or <c>run.sh</c>).</param>
/// <param name="CommandLineTemplate">Optional <c>commandline</c> template from the runtime's <c>toolmanifest.vdf</c>.</param>
public sealed record SteamRuntimeInstallation(
    SteamLinuxRuntimeKind Kind,
    string? AppId,
    string RootPath,
    string EntryPointPath,
    string? CommandLineTemplate);
