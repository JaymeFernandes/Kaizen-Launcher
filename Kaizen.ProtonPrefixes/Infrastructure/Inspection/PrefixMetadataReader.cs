// Why: Parses prefix metadata artifacts (system.reg, version, config_info, Steam compatdata AppID) from disk.

using Kaizen.ProtonPrefixes.Domain.Enums;

namespace Kaizen.ProtonPrefixes.Infrastructure.Inspection;

/// <summary>
/// Reads architecture, Proton version, configured Proton path, and Steam AppID metadata from prefix files.
/// </summary>
internal static class PrefixMetadataReader
{
    public static PrefixArchitecture ReadArchitecture(string systemRegistryPath)
    {
        if (!File.Exists(systemRegistryPath))
        {
            return PrefixArchitecture.Unknown;
        }

        try
        {
            using var reader = new StreamReader(systemRegistryPath);
            for (int i = 0; i < 20; i++)
            {
                string? line = reader.ReadLine();
                if (line is null)
                {
                    break;
                }

                string trimmed = line.Trim();
                if (string.Equals(trimmed, "#arch=win64", StringComparison.Ordinal))
                {
                    return PrefixArchitecture.Win64;
                }

                if (string.Equals(trimmed, "#arch=win32", StringComparison.Ordinal))
                {
                    return PrefixArchitecture.Win32;
                }

                if (trimmed.StartsWith('['))
                {
                    break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return PrefixArchitecture.Unknown;
    }

    public static string? ReadProtonVersion(string versionFilePath)
    {
        if (!File.Exists(versionFilePath))
        {
            return null;
        }

        try
        {
            string? firstLine = File.ReadLines(versionFilePath).FirstOrDefault();
            return string.IsNullOrWhiteSpace(firstLine) ? null : firstLine.Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static string? ReadConfiguredProtonPath(string configInfoPath)
    {
        if (!File.Exists(configInfoPath))
        {
            return null;
        }

        try
        {
            string[] lines = File.ReadAllLines(configInfoPath);
            if (lines.Length < 3)
            {
                return null;
            }

            // Proton config_info format:
            // line 0: CURRENT_PREFIX_VERSION
            // line 1: g_proton.fonts_dir (e.g. <proton>/files/share/fonts/ or <proton>/dist/share/fonts/)
            // line 2: g_proton.lib_dir   (e.g. <proton>/files/lib/ or <proton>/dist/lib/)
            string fontsLine = lines[1].Trim().TrimEnd('/');
            if (fontsLine.EndsWith("/share/fonts", StringComparison.Ordinal))
            {
                return StripDistOrFilesSuffix(fontsLine[..^"/share/fonts".Length]);
            }

            string libLine = lines[2].Trim().TrimEnd('/');
            if (libLine.EndsWith("/lib", StringComparison.Ordinal))
            {
                return StripDistOrFilesSuffix(libLine[..^"/lib".Length]);
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static string? InferSteamAppId(string rootPath)
    {
        string? parent = Path.GetDirectoryName(rootPath);
        if (string.IsNullOrEmpty(parent) ||
            !string.Equals(Path.GetFileName(parent), "compatdata", StringComparison.Ordinal))
        {
            return null;
        }

        string candidate = Path.GetFileName(rootPath);
        return candidate.Length > 0 && candidate.All(char.IsDigit) ? candidate : null;
    }

    private static string StripDistOrFilesSuffix(string path)
    {
        if (path.EndsWith("/files", StringComparison.Ordinal))
        {
            return path[..^"/files".Length];
        }

        if (path.EndsWith("/dist", StringComparison.Ordinal))
        {
            return path[..^"/dist".Length];
        }

        return path;
    }
}
