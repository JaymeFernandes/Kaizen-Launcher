// Why: Builds the complete Proton/Wine environment dictionary and translates ProtonVerb enums into CLI strings.

using System.Collections;
using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Domain.Options;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;

namespace Kaizen.ProtonPrefixes.Core.Environment;

/// <summary>
/// Builds environment variable dictionaries for running Proton and Wine tools against a prefix.
/// </summary>
public static class ProtonEnvironmentBuilder
{
    private const string SessionBusPrefix = "unix:path=";

    /// <summary>
    /// Builds a complete process environment dictionary for the given prefix and Proton installation.
    /// </summary>
    /// <param name="layout">The resolved prefix layout.</param>
    /// <param name="proton">The Proton installation to use.</param>
    /// <param name="options">Optional launch options controlling verbs, overrides, and logging.</param>
    /// <param name="runtime">Optional Steam Linux Runtime installation when wrapping Proton in a container runtime.</param>
    /// <param name="baseEnvironment">Optional base environment variables; defaults to the current process environment.</param>
    /// <returns>A mutable dictionary of environment variables ready to pass to a <see cref="CommandConfig"/>.</returns>
    public static Dictionary<string, string?> Build(
        ProtonPrefixLayout layout,
        ProtonInstallation proton,
        ProtonLaunchOptions? options = null,
        SteamRuntimeInstallation? runtime = null,
        IReadOnlyDictionary<string, string?>? baseEnvironment = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(proton);

        options ??= new ProtonLaunchOptions();

        // Step 1: Seed from explicit baseEnvironment or snapshot the current process environment.
        var env = SeedBaseEnvironment(baseEnvironment);
        RemoveMissingSessionBus(env);

        // Step 2: Populate mandatory Proton & Wine prefix paths.
        env["STEAM_COMPAT_DATA_PATH"] = layout.RootPath;
        env["WINEPREFIX"] = layout.WinePrefixPath;
        env["STEAM_COMPAT_SHADER_PATH"] = layout.ShaderCachePath;
        env["PROTONPATH"] = proton.RootPath;
        env["PROTON_VERB"] = FormatVerb(options.Verb);

        // Valve's proton script indexes os.environ["STEAM_COMPAT_CLIENT_INSTALL_PATH"] unconditionally.
        env["STEAM_COMPAT_CLIENT_INSTALL_PATH"] = !string.IsNullOrWhiteSpace(options.SteamClientInstallPath)
            ? Path.GetFullPath(LinuxPathUtilities.ExpandUserHome(options.SteamClientInstallPath))
            : layout.RootPath;

        string toolPaths = runtime is not null
            ? $"{proton.RootPath}:{runtime.RootPath}"
            : proton.RootPath;
        env["STEAM_COMPAT_TOOL_PATHS"] = toolPaths;
        env["STEAM_COMPAT_MOUNTS"] = toolPaths;

        // Step 3: Apply optional Steam/UMU metadata, architecture flags, logging, DLL overrides, and custom vars.
        ApplyOptionalLaunchSettings(env, options);
        ApplyCustomOverrides(env, options);

        return env;
    }

    /// <summary>
    /// Converts a <see cref="ProtonVerb"/> enum value to the exact CLI string expected by Proton.
    /// </summary>
    /// <param name="verb">The Proton verb.</param>
    /// <returns>The lowercase verb string.</returns>
    public static string FormatVerb(ProtonVerb verb) => verb switch
    {
        ProtonVerb.Run => "run",
        ProtonVerb.WaitForExitAndRun => "waitforexitandrun",
        ProtonVerb.RunInPrefix => "runinprefix",
        ProtonVerb.DestroyPrefix => "destroyprefix",
        ProtonVerb.GetCompatPath => "getcompatpath",
        ProtonVerb.GetNativePath => "getnativepath",
        _ => throw new ArgumentOutOfRangeException(nameof(verb), verb, "Unsupported Proton verb.")
    };

    private static Dictionary<string, string?> SeedBaseEnvironment(
        IReadOnlyDictionary<string, string?>? baseEnvironment)
    {
        var env = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (baseEnvironment is not null)
        {
            foreach (KeyValuePair<string, string?> entry in baseEnvironment)
            {
                env[entry.Key] = entry.Value;
            }

            return env;
        }

        foreach (DictionaryEntry entry in System.Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string key && entry.Value is string value)
            {
                env[key] = value;
            }
        }

        return env;
    }

    private static void ApplyOptionalLaunchSettings(
        Dictionary<string, string?> env,
        ProtonLaunchOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.InstallPath))
        {
            env["STEAM_COMPAT_INSTALL_PATH"] = Path.GetFullPath(LinuxPathUtilities.ExpandUserHome(options.InstallPath));
        }
        else if (!env.ContainsKey("STEAM_COMPAT_INSTALL_PATH"))
        {
            env["STEAM_COMPAT_INSTALL_PATH"] = string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(options.GameId))
        {
            env["GAMEID"] = options.GameId;
            env["UMU_ID"] = options.GameId;
        }

        if (!string.IsNullOrWhiteSpace(options.Store))
        {
            env["STORE"] = options.Store;
        }

        if (!string.IsNullOrWhiteSpace(options.SteamAppId))
        {
            env["STEAM_COMPAT_APP_ID"] = options.SteamAppId;
            env["SteamAppId"] = options.SteamAppId;
            env["SteamGameId"] = options.SteamAppId;
        }

        if (options.Architecture == PrefixArchitecture.Wow64)
        {
            env["PROTON_USE_WOW64"] = "1";
            env["WINEARCH"] = "wow64";
        }
        else if (options.Architecture == PrefixArchitecture.Win32)
        {
            env["WINEARCH"] = "win32";
        }
        else if (options.Architecture == PrefixArchitecture.Win64)
        {
            env.Remove("WINEARCH");
        }

        if (options.EnableProtonLog)
        {
            env["PROTON_LOG"] = "1";
        }

        if (!string.IsNullOrWhiteSpace(options.ProtonLogDirectory))
        {
            env["PROTON_LOG_DIR"] = Path.GetFullPath(LinuxPathUtilities.ExpandUserHome(options.ProtonLogDirectory));
        }

        if (!string.IsNullOrWhiteSpace(options.DllOverrides))
        {
            if (env.TryGetValue("WINEDLLOVERRIDES", out string? existingOverrides) &&
                !string.IsNullOrWhiteSpace(existingOverrides))
            {
                env["WINEDLLOVERRIDES"] = $"{existingOverrides.TrimEnd(';')};{options.DllOverrides}";
            }
            else
            {
                env["WINEDLLOVERRIDES"] = options.DllOverrides;
            }
        }
    }

    private static void ApplyCustomOverrides(
        Dictionary<string, string?> env,
        ProtonLaunchOptions options)
    {
        if (options.EnvironmentVariables is null)
        {
            return;
        }

        foreach (KeyValuePair<string, string> entry in options.EnvironmentVariables)
        {
            if (string.IsNullOrEmpty(entry.Key) || entry.Key.Contains('\0') || entry.Key.Contains('='))
            {
                throw new ArgumentException($"Invalid environment variable key '{entry.Key}'.", nameof(options));
            }

            if (entry.Value is null || entry.Value.Contains('\0'))
            {
                throw new ArgumentException($"Invalid value for environment variable '{entry.Key}'.", nameof(options));
            }

            env[entry.Key] = entry.Value;
        }
    }

    private static void RemoveMissingSessionBus(IDictionary<string, string?> environment)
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
}
