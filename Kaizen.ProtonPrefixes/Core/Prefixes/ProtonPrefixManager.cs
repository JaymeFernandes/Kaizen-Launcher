// Why: Defines the ProtonPrefixManager entry point, dependency wiring, and host discovery delegation.

using Kaizen.ProtonPrefixes.Domain.Abstractions;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Domain.Options;
using Kaizen.ProtonPrefixes.Infrastructure.Discovery;
using Kaizen.ProtonPrefixes.Infrastructure.Execution;
using Kaizen.ProtonPrefixes.Infrastructure.Inspection;
using Kaizen.ProtonPrefixes.Infrastructure.Linux;

namespace Kaizen.ProtonPrefixes.Core.Prefixes;

/// <summary>
/// Manages creation, discovery, inspection, and removal of Proton prefixes on Linux.
/// </summary>
public sealed partial class ProtonPrefixManager : IProtonPrefixManager
{
    private readonly ProtonPrefixManagerOptions _options;
    private readonly IPrefixInspector _inspector;
    private readonly IProcessRunner _processRunner;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonPrefixManager"/> class with default options.
    /// </summary>
    public ProtonPrefixManager() : this(new ProtonPrefixManagerOptions())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonPrefixManager"/> class.
    /// </summary>
    /// <param name="options">Manager configuration options.</param>
    public ProtonPrefixManager(ProtonPrefixManagerOptions options)
        : this(options, discovery: null, inspector: null, processRunner: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtonPrefixManager"/> class with explicit dependencies for testing or DI.
    /// </summary>
    /// <param name="options">Manager configuration options.</param>
    /// <param name="discovery">Optional Proton/Steam discovery service.</param>
    /// <param name="inspector">Optional prefix layout inspector.</param>
    /// <param name="processRunner">Optional process runner passed to created <see cref="ProtonPrefix"/> instances.</param>
    public ProtonPrefixManager(
        ProtonPrefixManagerOptions options,
        IProtonDiscovery? discovery,
        IPrefixInspector? inspector = null,
        IProcessRunner? processRunner = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        Discovery = discovery ?? new ProtonDiscovery();
        _inspector = inspector ?? PrefixInspector.Default;
        _processRunner = processRunner ?? new ProcessRunner();

        string root = !string.IsNullOrWhiteSpace(options.PrefixesRootPath)
            ? Path.GetFullPath(LinuxPathUtilities.ExpandUserHome(options.PrefixesRootPath))
            : Path.Combine(LinuxPathUtilities.GetXdgDataHome(preferHostInFlatpak: true), "kaizen", "prefixes");

        PrefixesRootPath = LinuxPathUtilities.TrimTrailingSeparator(root);
        if (PrefixesRootPath == "/")
        {
            throw new ArgumentException("PrefixesRootPath cannot be the filesystem root.", nameof(options));
        }
    }

    /// <summary>
    /// Gets the resolved root directory where managed prefixes are stored.
    /// </summary>
    public string PrefixesRootPath { get; }

    /// <summary>
    /// Gets the discovery service used to locate Steam and Proton installations.
    /// </summary>
    public IProtonDiscovery Discovery { get; }

    /// <summary>
    /// Discovers all available Proton installations on the system.
    /// </summary>
    /// <param name="additionalSearchPaths">Optional extra directories to scan for Proton builds.</param>
    public IReadOnlyList<ProtonInstallation> DiscoverProtonInstallations(
        IEnumerable<string>? additionalSearchPaths = null)
    {
        IEnumerable<string> combinedExtra = additionalSearchPaths is null
            ? _options.AdditionalProtonSearchPaths
            : _options.AdditionalProtonSearchPaths.Concat(additionalSearchPaths);

        return Discovery.DiscoverProtonInstallations(combinedExtra, _options.AdditionalSteamPaths);
    }

    /// <summary>
    /// Discovers Steam installations (both traditional and Flatpak) on the system.
    /// </summary>
    public IReadOnlyList<SteamInstallation> DiscoverSteamInstallations()
    {
        return Discovery.DiscoverSteamInstallations(_options.AdditionalSteamPaths);
    }

    private string ResolveNameOrPath(string nameOrPath)
    {
        string expanded = LinuxPathUtilities.ExpandUserHome(nameOrPath);
        if (Path.IsPathRooted(expanded) ||
            expanded.Contains(Path.DirectorySeparatorChar) ||
            expanded.Contains(Path.AltDirectorySeparatorChar))
        {
            return LinuxPathUtilities.TrimTrailingSeparator(Path.GetFullPath(expanded));
        }

        return LinuxPathUtilities.TrimTrailingSeparator(Path.Combine(PrefixesRootPath, expanded));
    }
}
