# Kaizen.ProtonPrefixes — Architecture & Study Guide

[🇧🇷 Ler em Português (pt-BR)](./ARCHITECTURE.pt-BR.md) · [README (EN)](./README.md) · [README (pt-BR)](./README.pt-BR.md)

`Kaizen.ProtonPrefixes` is a standalone C# library designed with a pragmatic **Clean Architecture** layout. Its goal is to keep domain rules and prefix orchestration completely independent from Linux OS primitives, VDF parsing, and `System.Diagnostics.Process`.

---

## Dependency Rule & Mental Model

```text
+---------------------------------------------------------------+
|                    Core (Business Logic)                      |
|  ProtonPrefixManager  -->  ProtonPrefix  -->  CommandBuilder  |
|  ProtonEnvironmentBuilder                                     |
+-------------------------------+-------------------------------+
                                | depends on Domain contracts
                                v
+---------------------------------------------------------------+
|               Domain (Contracts & Pure Models)                |
|  Models (immutable records) | Options | Enums | Exceptions    |
|  Abstractions (IProcessRunner, IProtonDiscovery, ...)         |
+-------------------------------^-------------------------------+
                                | implements Domain contracts
+-------------------------------+-------------------------------+
|             Infrastructure (External World / Linux)           |
|  Execution (CommandBuilder, CommandLineParser, ProcessRunner) |
|  Discovery (SteamInstallationScanner, ProtonBuildScanner)     |
|  Inspection (PrefixLayoutDetector, Validator, MetadataReader) |
|  Linux (LinuxSyscalls, LinuxProcMonitor, LinuxPathUtilities)  |
|  Parsing (VdfParser)                                          |
+---------------------------------------------------------------+
```

> **Golden Rule:** `Domain` has **zero** dependencies on `Core` or `Infrastructure`. `Core` expresses prefix lifecycle and execution policies against `Domain` abstractions (`IProcessRunner`, `IProtonDiscovery`, `IPrefixInspector`). `Infrastructure` owns all contact with Linux (`libc`, `/proc`, symlinks, filesystem, VDF files, and `Process`).

---

## Directory & Layer Map

| Folder | Layer | Responsibility | Key Files |
| :--- | :--- | :--- | :--- |
| `Domain/Models/` | Domain | Immutable data snapshots (`record`) | `CommandConfig`, `ProtonInstallation`, `ProtonPrefixInfo`, `ProtonPrefixLayout`, `ProtonProcessResult`, `SteamInstallation`, `SteamRuntimeInstallation` |
| `Domain/Options/` | Domain | Immutable option records (`init`) | `PrefixOptions`, `PrefixInitializeOptions`, `ProtonLaunchOptions`, `ProtonPrefixManagerOptions` |
| `Domain/Abstractions/` | Domain | Dependency-inversion ports | `IProcessRunner`, `IProtonDiscovery`, `IPrefixInspector` |
| `Domain/Enums/` | Domain | Strongly typed domain vocabulary | `ProtonVerb`, `ProtonExecutionBackend`, `PrefixArchitecture`, `PrefixLayoutKind`, `ProtonFlavor`, `SteamLinuxRuntimeKind` |
| `Domain/Exceptions/` | Domain | Domain-specific failures | `ProtonPrefixException`, `ProtonInstallationException`, `ProtonProcessException`, `PrefixInUseException` |
| `Core/Prefixes/` | Core | Prefix orchestration & lifecycle | `IProtonPrefixManager`, `ProtonPrefixManager` (`.Listing.cs`, `.Lifecycle.cs`), `ProtonPrefix` (`.Environment.cs`, `.Execution.cs`, `.Lifecycle.cs`, `.Proton.cs`) |
| `Core/Environment/` | Core | Proton/Wine env var assembly | `ProtonEnvironmentBuilder` |
| `Infrastructure/Execution/` | Infrastructure | Fluent command building & process execution | `CommandBuilder`, `CommandLineParser`, `ProcessRunner` |
| `Infrastructure/Discovery/` | Infrastructure | Steam, SLR, UMU, and Proton scanners | `ProtonDiscovery`, `SteamInstallationScanner`, `ProtonBuildScanner` |
| `Infrastructure/Inspection/` | Infrastructure | Prefix layout detection & security checks | `PrefixInspector`, `PrefixLayoutDetector`, `PrefixLayoutValidator`, `PrefixMetadataReader` |
| `Infrastructure/Linux/` | Infrastructure | Native Linux OS integration | `LinuxSyscalls`, `LinuxProcMonitor`, `LinuxPathUtilities` |
| `Infrastructure/Parsing/` | Infrastructure | Valve KeyValues parser | `VdfParser` |

---

## Execution Pipeline (Step by Step)

1. **Entry (`Core/Prefixes/ProtonPrefix.Execution.cs`):** Caller invokes `RunAsync` or `RunInPrefixAsync` with optional `ProtonLaunchOptions`.
2. **Backend Resolution (`ProtonPrefix.Environment.cs` & `Execution.cs`):**
   - Resolves Steam Linux Runtime (`FindRuntime`) and/or `umu-run` (`DiscoverUmuLauncher`).
   - Builds the environment dictionary via `ProtonEnvironmentBuilder.Build(...)`, sanitizing stale `DBUS_SESSION_BUS_ADDRESS` sockets and applying `WINEDLLOVERRIDES`, `WINEARCH`, `PROTON_LOG`, and custom variables.
   - Selects **one** execution strategy: `UMU` (`umu-run`), `Steam Linux Runtime` (`_v2-entry-point` / `run.sh`), or direct `proton`.
3. **Command Assembly (`Infrastructure/Execution/CommandBuilder.cs`):**
   - Sets working directory, isolated environment, timeout, executable, and arguments.
   - If `LaunchCommandTemplate` is provided, `ApplyLaunchTemplate` tokenizes arguments via `CommandLineParser`, moves leading `KEY=VALUE` pairs into environment variables, and expands `%command%` (or appends trailing arguments).
   - Builds an immutable `CommandConfig`, then applies `ProtonLaunchOptions.TransformCommand` if supplied (for external sandboxing such as `bwrap`).
4. **Process Execution & Cancellation (`Infrastructure/Execution/ProcessRunner.cs`):**
   - `ProcessRunner.RunAsync(config, cancellationToken)` instantiates `ProcessStartInfo` and `System.Diagnostics.Process` locally inside `using`.
   - Reads redirected `stdout` and `stderr` asynchronously alongside `WaitForExitAsync`.
   - If cancelled or timed out, `TerminateProcessTreeAsync` collects descendant PIDs from `/proc`, sends `SIGTERM` (giving `wineserver` 2 seconds to flush), calls `process.Kill(entireProcessTree: true)`, and sends `SIGKILL` to any detached descendants.

---

## Security & Robustness Design Choices

- **No Shell Execution (`UseShellExecute = false`):** Arguments are passed through `ProcessStartInfo.ArgumentList` so spaces, quotes, and special characters are never mangled by `/bin/sh`.
- **Symlink Escape Protection (`PrefixLayoutValidator.cs`):** Resolves `pfx` and `drive_c` symlinks canonically and verifies they stay inside `RootPath` / `WinePrefixPath` before inspecting or deleting directories.
- **Protected Root Guards (`ProtonPrefixManager.Lifecycle.cs`):** Refuses to create or delete `/`, `PrefixesRootPath`, or symlinked prefix roots.
- **Process Locking Detection (`LinuxProcMonitor.cs`):** Scans `/proc/<pid>/environ` for `WINEPREFIX` and `STEAM_COMPAT_DATA_PATH` to prevent deleting or destroying active prefixes without `stopRunningProcesses: true`.

---

## Reading Guide (How to Study This Codebase)

If you revisit this project months from now, read the files in this order:

1. **`Domain/Models/CommandConfig.cs` & `ProtonPrefixInfo.cs`** — understand the core immutable data structures.
2. **`Domain/Abstractions/IProcessRunner.cs`, `IProtonDiscovery.cs`, `IPrefixInspector.cs`** — see the boundaries between Core and Infrastructure.
3. **`Core/Prefixes/ProtonPrefixManager.cs` (`.Listing.cs`, `.Lifecycle.cs`)** — see how prefixes are listed, provisioned, and safely deleted.
4. **`Core/Prefixes/ProtonPrefix.Execution.cs` & `Core/Environment/ProtonEnvironmentBuilder.cs`** — follow how launch options become a `CommandConfig`.
5. **`Infrastructure/Execution/CommandBuilder.cs`, `CommandLineParser.cs`, `ProcessRunner.cs`** — inspect `%command%` expansion, sandbox wrapping, and process-tree cleanup.
6. **`Infrastructure/Inspection/` & `Infrastructure/Discovery/`** — explore layout detection, anti-escape validation, and `.vdf` manifest scanning.
7. **`Infrastructure/Linux/`** — review low-level `/proc` traversal and `libc` P/Invoke syscalls (`ioctl` casefold, `kill`).
