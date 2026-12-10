// Why: Implements IPrefixInspector as a unified facade over layout detection, validation, metadata, and process checks.

using Kaizen.ProtonPrefixes.Domain.Abstractions;
using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;

namespace Kaizen.ProtonPrefixes.Infrastructure.Inspection;

/// <summary>
/// Inspects Proton and Wine prefix directories on Linux to resolve layout, validity, metadata, and active processes.
/// </summary>
public sealed class PrefixInspector : IPrefixInspector
{
    /// <summary>
    /// Gets a shared default <see cref="PrefixInspector"/> instance.
    /// </summary>
    public static PrefixInspector Default { get; } = new();

    /// <inheritdoc />
    public ProtonPrefixLayout DetectLayout(string path) => PrefixLayoutDetector.Detect(path);

    /// <inheritdoc />
    public bool ValidateLayout(ProtonPrefixLayout layout, out string? error)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return PrefixLayoutValidator.Validate(layout, out error);
    }

    /// <inheritdoc />
    public bool IsInitialized(ProtonPrefixLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return PrefixLayoutValidator.IsInitialized(layout);
    }

    /// <inheritdoc />
    public PrefixArchitecture ReadArchitecture(string systemRegistryPath) =>
        PrefixMetadataReader.ReadArchitecture(systemRegistryPath);

    /// <inheritdoc />
    public string? ReadConfiguredProtonPath(string configInfoPath) =>
        PrefixMetadataReader.ReadConfiguredProtonPath(configInfoPath);

    /// <inheritdoc />
    public ProtonPrefixInfo Inspect(string path)
    {
        ProtonPrefixLayout layout = DetectLayout(path);
        bool isValid = ValidateLayout(layout, out string? validationError);
        bool isInitialized = isValid && IsInitialized(layout);

        PrefixArchitecture arch = isInitialized || File.Exists(layout.SystemRegistryPath)
            ? ReadArchitecture(layout.SystemRegistryPath)
            : PrefixArchitecture.Unknown;

        string? protonVersion = PrefixMetadataReader.ReadProtonVersion(layout.VersionFilePath);
        string? protonPath = ReadConfiguredProtonPath(layout.ConfigInfoPath);
        string? steamAppId = PrefixMetadataReader.InferSteamAppId(layout.RootPath);
        IReadOnlyList<int> activePids = Directory.Exists(layout.RootPath)
            ? LinuxProcMonitor.GetActiveProcessIdsForPrefix(layout.RootPath, layout.WinePrefixPath)
            : [];

        DateTimeOffset? createdUtc = null;
        DateTimeOffset? modifiedUtc = null;
        if (Directory.Exists(layout.RootPath))
        {
            var dirInfo = new DirectoryInfo(layout.RootPath);
            createdUtc = new DateTimeOffset(dirInfo.CreationTimeUtc, TimeSpan.Zero);
            modifiedUtc = new DateTimeOffset(dirInfo.LastWriteTimeUtc, TimeSpan.Zero);
        }

        string name = Path.GetFileName(layout.RootPath);
        if (string.IsNullOrEmpty(name))
        {
            name = layout.RootPath;
        }

        return new ProtonPrefixInfo
        {
            Name = name,
            RootPath = layout.RootPath,
            WinePrefixPath = layout.WinePrefixPath,
            LayoutKind = layout.LayoutKind,
            IsValid = isValid,
            ValidationError = validationError,
            IsInitialized = isInitialized,
            Architecture = arch,
            ProtonVersion = protonVersion,
            ConfiguredProtonPath = protonPath,
            SteamAppId = steamAppId,
            HasActiveProcesses = activePids.Count > 0,
            ActiveProcessIds = activePids,
            CreatedAtUtc = createdUtc,
            LastModifiedUtc = modifiedUtc,
            Layout = layout
        };
    }
}
