using Kaizen.ProtonPrefixes.Internal;
using Kaizen.ProtonPrefixes.Models;
using Kaizen.ProtonPrefixes.Models.Options;

namespace Kaizen.ProtonPrefixes.Proton;

public partial class ProtonPrefix
{
    /// <summary>
    /// Builds the process environment variables required to launch tools or applications inside this prefix.
    /// </summary>
    /// <param name="options">Optional launch configuration.</param>
    /// <param name="protonOverride">Optional Proton installation overriding <see cref="Proton"/>.</param>
    /// <returns>A dictionary of environment variables.</returns>
    /// <exception cref="ProtonInstallationException">Thrown when no Proton installation is configured or resolvable.</exception>
    public Dictionary<string, string?> BuildEnvironment(
        ProtonLaunchOptions? options = null,
        ProtonInstallation? protonOverride = null)
    {
        ProtonInstallation proton = protonOverride ?? Proton ?? TryResolveConfiguredProton(Layout)
            ?? throw new ProtonInstallationException(
                $"No Proton installation is associated with prefix '{RootPath}'. Specify one explicitly.");

        options ??= new ProtonLaunchOptions();
        SteamRuntimeInstallation? runtime = ResolveRuntimeIfRequested(
            proton,
            options.UseSteamRuntimeIfAvailable,
            options.ExecutionBackend,
            out _);

        string? steamClientPath = ResolveSteamClientInstallPath(options.SteamClientInstallPath);
        var effectiveOptions = new ProtonLaunchOptions
        {
            Verb = options.Verb,
            ExecutionBackend = options.ExecutionBackend,
            UseSteamRuntimeIfAvailable = options.UseSteamRuntimeIfAvailable,
            InstallPath = options.InstallPath,
            WorkingDirectory = options.WorkingDirectory,
            SteamClientInstallPath = steamClientPath,
            GameId = options.GameId,
            SteamAppId = options.SteamAppId,
            Store = options.Store,
            Architecture = options.Architecture ?? (_requestedArchitecture != PrefixArchitecture.Unknown ? _requestedArchitecture : null),
            EnableProtonLog = options.EnableProtonLog,
            ProtonLogDirectory = options.ProtonLogDirectory,
            DllOverrides = options.DllOverrides,
            EnvironmentVariables = options.EnvironmentVariables,
            Timeout = options.Timeout
        };

        return ProtonEnvironmentBuilder.Build(Layout, proton, effectiveOptions, runtime);
    }

    private string ResolveSteamClientInstallPath(string? explicitSteamClientPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitSteamClientPath))
        {
            return Path.GetFullPath(LinuxNative.ExpandUserHome(explicitSteamClientPath));
        }

        IReadOnlyList<SteamInstallation> steamInstallations =
            _discovery.DiscoverSteamInstallations(_managerOptions.AdditionalSteamPaths);

        return steamInstallations.Count > 0 ? steamInstallations[0].RootPath : Layout.RootPath;
    }

    private SteamRuntimeInstallation? ResolveRuntimeIfRequested(
        ProtonInstallation proton,
        bool useSteamRuntimeIfAvailable,
        ProtonExecutionBackend backend,
        out string? umuLauncher)
    {
        umuLauncher = backend == ProtonExecutionBackend.UmuLauncher || backend == ProtonExecutionBackend.Auto
            ? _discovery.DiscoverUmuLauncher(_managerOptions.UmuLauncherPath)
            : null;

        if (!useSteamRuntimeIfAvailable || backend == ProtonExecutionBackend.UmuLauncher)
        {
            return null;
        }

        if (proton.RequiredRuntime is SteamLinuxRuntimeKind.None or SteamLinuxRuntimeKind.Unknown)
        {
            return null;
        }

        return _discovery.FindRuntime(proton.RequiredRuntime, _managerOptions.AdditionalSteamPaths);
    }
}