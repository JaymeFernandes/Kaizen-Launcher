# Kaizen.ProtonPrefixes

[🇧🇷 Ler em Português (pt-BR)](./README.pt-BR.md) · [Architecture (EN)](./ARCHITECTURE.md) · [Arquitetura (pt-BR)](./ARCHITECTURE.pt-BR.md)

An independent **.NET 10 / C#** class library for discovering Steam, Steam Linux Runtimes, UMU (`umu-run`), and Proton installations on Linux, managing Proton/Wine prefix lifecycles, and executing Windows/Linux processes with clean environment isolation, `%command%` expansion, sandbox wrapping, and process-tree cancellation.

---

## Key Features

- **Zero mandatory external runtime dependency:** Works directly with Proton builds (`DirectProton`), automatically wraps with Steam Linux Runtime (`Scout`, `Soldier`, `Sniper`, `SteamRt4`, `SteamRt4Arm64`) when present, or delegates to `umu-run` (`UmuLauncher`) — selectable globally or per call.
- **Steam & Proton Discovery:** Scans traditional and Flatpak Steam roots, parses `libraryfolders.vdf`, `toolmanifest.vdf`, and `compatibilitytool.vdf`, classifies `ProtonFlavor` (`OfficialValve`, `GeProton`, `Custom`), and detects 32-bit Unix Wine support (`SupportsWin32`).
- **Prefix Layout Inspection & Safety:** Detects `ProtonCompatData` (`pfx/`), `SymlinkedProton` (`pfx -> .`), and `TraditionalWine` layouts, reads `system.reg` architecture and `config_info`, enables Linux `FS_CASEFOLD_FL` on empty `drive_c` directories, and rejects symlink escapes outside the prefix root.
- **Builder-Based Command Execution:** Separates immutable command configuration (`CommandConfig`) and fluent assembly (`CommandBuilder`) from process creation/execution (`ProcessRunner`), ensuring `System.Diagnostics.Process` is only instantiated inside `RunAsync`.
- **Steam-Style `%command%` & Sandbox Wrapping:** Parses quoted/escaped user arguments via `CommandLineParser`, expands `%command%` and leading `KEY=VALUE` environment variables via `ApplyLaunchTemplate`, and wraps commands in external sandboxes (`bwrap`, `firejail`, `gamescope`, etc.) via `WrapWith` or `ProtonLaunchOptions.TransformCommand`.
- **Orphan-Free Cancellation:** Cancelling a `CancellationToken` or hitting a `Timeout` gracefully sends `SIGTERM` to descendants and root, waits up to 2s for `wineserver` to flush registry hives, and escalates to `Process.Kill(entireProcessTree: true)` + `SIGKILL` for detached children.

---

## Namespaces Overview

| Namespace | Responsibility |
| :--- | :--- |
| `Kaizen.ProtonPrefixes.Domain.Models` | Immutable `record` DTOs (`CommandConfig`, `ProtonInstallation`, `ProtonPrefixInfo`, `ProtonPrefixLayout`, `ProtonProcessResult`, `SteamInstallation`, `SteamRuntimeInstallation`). |
| `Kaizen.ProtonPrefixes.Domain.Options` | Configuration records (`ProtonPrefixManagerOptions`, `PrefixOptions`, `PrefixInitializeOptions`, `ProtonLaunchOptions`). |
| `Kaizen.ProtonPrefixes.Domain.Abstractions` | Dependency-inversion contracts (`IProcessRunner`, `IProtonDiscovery`, `IPrefixInspector`). |
| `Kaizen.ProtonPrefixes.Domain.Enums` | Strongly typed enums (`ProtonVerb`, `ProtonExecutionBackend`, `PrefixArchitecture`, `PrefixLayoutKind`, `ProtonFlavor`, `SteamLinuxRuntimeKind`). |
| `Kaizen.ProtonPrefixes.Domain.Exceptions` | Domain exceptions (`ProtonPrefixException`, `ProtonInstallationException`, `ProtonProcessException`, `PrefixInUseException`). |
| `Kaizen.ProtonPrefixes.Core.Prefixes` | Business orchestration (`IProtonPrefixManager`, `ProtonPrefixManager`, `ProtonPrefix`). |
| `Kaizen.ProtonPrefixes.Core.Environment` | Environment dictionary assembly (`ProtonEnvironmentBuilder`). |
| `Kaizen.ProtonPrefixes.Infrastructure.Execution` | `CommandBuilder`, `CommandLineParser`, `ProcessRunner`. |
| `Kaizen.ProtonPrefixes.Infrastructure.Discovery` | `ProtonDiscovery` (Steam, SLR, Proton, UMU scanners). |
| `Kaizen.ProtonPrefixes.Infrastructure.Inspection` | `PrefixInspector` (layout detection, validation, metadata reading). |

---

## Quick Start

### 1. Create a `ProtonPrefixManager` and Discover Proton Builds

```csharp
using Kaizen.ProtonPrefixes.Core.Prefixes;
using Kaizen.ProtonPrefixes.Domain.Enums;
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Domain.Options;

var manager = new ProtonPrefixManager(new ProtonPrefixManagerOptions
{
    PrefixesRootPath = "~/Games/KaizenPrefixes",
    AdditionalProtonSearchPaths = ["~/ProtonBuilds"],
    IncludeSteamCompatDataInListing = false,
    DefaultExecutionBackend = ProtonExecutionBackend.Auto,
    UseSteamRuntimeIfAvailable = true
});

IReadOnlyList<SteamInstallation> steamInstalls = manager.DiscoverSteamInstallations();
IReadOnlyList<ProtonInstallation> protons = manager.DiscoverProtonInstallations();

ProtonInstallation proton = protons.First(p => p.Flavor == ProtonFlavor.GeProton);
```

### 2. Create and Initialize a Prefix

```csharp
using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));

ProtonPrefix prefix = await manager.CreateAsync(new PrefixOptions
{
    Name = "MyGame",
    Proton = proton,
    Architecture = PrefixArchitecture.Win64,
    EnableCasefold = true,
    Initialize = true,
    InitializeOptions = new PrefixInitializeOptions
    {
        GameId = "umu-1245620",
        SteamAppId = "1245620",
        Store = "steam"
    }
}, cts.Token);
```

### 3. Run Games and Tools Inside the Prefix

Use `RunAsync` for launching games/installers (defaults to `waitforexitandrun`) and `RunInPrefixAsync` for quick tools inside an initialized prefix (`runinprefix`):

```csharp
// Launch a game
ProtonProcessResult gameResult = await prefix.RunAsync(
    executable: "/mnt/games/MyGame/game.exe",
    arguments: ["-windowed"],
    options: new ProtonLaunchOptions
    {
        WorkingDirectory = "/mnt/games/MyGame",
        InstallPath = "/mnt/games/MyGame",
        GameId = "umu-1245620",
        SteamAppId = "1245620",
        DllOverrides = "d3d11=n,b;dxgi=n,b",
        EnableProtonLog = true,
        ProtonLogDirectory = "~/logs/kaizen",
        EnvironmentVariables = new Dictionary<string, string>
        {
            ["MANGOHUD"] = "1"
        }
    },
    cancellationToken: cancellationToken);

// Run a Wine builtin tool inside the prefix
ProtonProcessResult cfgResult = await prefix.RunInPrefixAsync("winecfg", cancellationToken: cancellationToken);
```

---

## Execution Backends: Direct Proton, SLR, and UMU

`Kaizen.ProtonPrefixes` supports both **native/direct Proton** and **`umu-run`**, selectable per call via `ProtonLaunchOptions.ExecutionBackend`:

| Backend | Behavior |
| :--- | :--- |
| `ProtonExecutionBackend.Auto` *(default)* | Uses **Steam Linux Runtime + Proton** when required and available; if SLR is missing and `umu-run` is found, falls back to **UMU**; otherwise runs **Proton directly**. |
| `ProtonExecutionBackend.DirectProton` | Invokes `<proton>/proton` directly (wrapped in SLR if `UseSteamRuntimeIfAvailable = true`, or pure Proton if `false`). Does not require `umu-run`. |
| `ProtonExecutionBackend.UmuLauncher` | Forces execution through `umu-run` (`GAMEID`, `UMU_ID`, `STORE`, `PROTONPATH`, `WINEPREFIX`). Throws `ProtonInstallationException` if `umu-run` is not found. |

You can mix backends on the same prefix (for instance, `DirectProton` for `winecfg` and `UmuLauncher` for launching a game). Internal helpers such as `ConvertToWindowsPathAsync`, `ConvertToLinuxPathAsync`, and `DestroyProtonFilesAsync` explicitly use `DirectProton` without SLR for fast execution.

---

## `%command%` Templates, User Arguments, and Sandboxing

### Standalone `CommandBuilder` + `CommandConfig` + `ProcessRunner`

```csharp
using Kaizen.ProtonPrefixes.Domain.Models;
using Kaizen.ProtonPrefixes.Infrastructure.Execution;

CommandConfig config = new CommandBuilder()
    .WithFileName("protontricks")
    .WithArguments("-q", "12345", "vcrun2022")
    .WithWorkingDirectory("/home/user")
    .WithEnvironmentVariable("WINEPREFIX", prefix.WinePrefixPath)
    .WithTimeout(TimeSpan.FromMinutes(3))
    .Build();

var runner = new ProcessRunner();
ProtonProcessResult result = await runner.RunAsync(config, cancellationToken);
```

### Wrapping in a Sandbox (`bwrap`, `firejail`, `gamescope`) + `%command%`

`CommandBuilder` supports:
- `ApplyLaunchTemplate(string? template)`: tokenizes quotes/escapes via `CommandLineParser`, extracts leading `KEY=VALUE` pairs into `EnvironmentVariables`, expands `%command%` into the wrapped command, or appends plain extra arguments when `%command%` is omitted.
- `WrapWith(string wrapperFileName, params string[] wrapperArguments)`: wraps the current command inside an outer executable.
- `AddCommand(CommandConfig command)`: embeds an existing `CommandConfig` into an outer builder.

Inside `ProtonPrefix.RunAsync`, combine `LaunchCommandTemplate` and `TransformCommand`:

```csharp
ProtonProcessResult result = await prefix.RunAsync(
    executable: "/mnt/games/MyGame/game.exe",
    arguments: ["--from-launcher"],
    options: new ProtonLaunchOptions
    {
        // Steam-style launch input from user settings
        LaunchCommandTemplate = "MANGOHUD=1 gamemoderun %command% -dx11 \"--profile=Main Save\"",

        // Optional outer sandbox layer (keeps Domain decoupled from Infrastructure)
        TransformCommand = cmd => new CommandBuilder(cmd)
            .WrapWith("bwrap", "--unshare-net", "--ro-bind", "/", "/", "--")
            .Build()
    },
    cancellationToken: cancellationToken);
```

---

## Prefix Inspection, Path Conversion, and Lifecycle Management

```csharp
// Inspect layout, validity, architecture, and active processes
ProtonPrefixInfo info = await prefix.GetInfoAsync(cancellationToken);

// Convert paths between Linux and Wine/Windows
string winPath = await prefix.ConvertToWindowsPathAsync("/home/user/mod.exe", cancellationToken);
string linuxPath = await prefix.ConvertToLinuxPathAsync(@"C:\windows\system32", cancellationToken);

// Upgrade/switch Proton version on a prefix
await prefix.ChangeProtonAsync(newProton, upgradeIfInitialized: true, cancellationToken);

// Stop active processes and safely delete prefix
if (prefix.HasActiveProcesses())
{
    await prefix.StopProcessesAsync(force: false, cancellationToken);
}

await manager.DeleteAsync(prefix, stopRunningProcesses: true, cancellationToken);
```

---

## Error Handling

All domain exceptions inherit from `ProtonPrefixException`:

- `ProtonInstallationException`: missing or invalid Proton build, or `umu-run` requested but not found.
- `PrefixInUseException`: destructive operation (`DeleteAsync` with `stopRunningProcesses: false` or `DestroyProtonFilesAsync`) attempted while OS processes hold the prefix (`ActiveProcessIds`).
- `ProtonProcessException`: process failed to start, timed out, or returned an unexpected non-zero exit code (`ExitCode`, `StandardOutput`, `StandardError`).
- `ProtonPrefixException`: base validation/filesystem/Win32-support errors.

---

## Dependency Injection & Testing

Register the abstractions in your DI container (for example, in an Avalonia desktop launcher):

```csharp
services.AddSingleton<IProcessRunner, ProcessRunner>();
services.AddSingleton<IProtonDiscovery, ProtonDiscovery>();
services.AddSingleton<IPrefixInspector>(_ => PrefixInspector.Default);
services.AddSingleton<IProtonPrefixManager>(sp => new ProtonPrefixManager(
    new ProtonPrefixManagerOptions { PrefixesRootPath = "~/Games/KaizenPrefixes" },
    sp.GetRequiredService<IProtonDiscovery>(),
    sp.GetRequiredService<IPrefixInspector>(),
    sp.GetRequiredService<IProcessRunner>()));
```

Run the included test suite from the repository root:

```bash
dotnet run --project Kaizen.ProtonPrefixes.Tests/Kaizen.ProtonPrefixes.Tests.csproj
```
