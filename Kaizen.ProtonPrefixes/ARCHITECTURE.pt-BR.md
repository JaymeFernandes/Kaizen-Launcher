# Kaizen.ProtonPrefixes — Arquitetura e Guia de Estudo

[🇺🇸 Read in English](./ARCHITECTURE.md) · [README (pt-BR)](./README.pt-BR.md) · [README (EN)](./README.md)

`Kaizen.ProtonPrefixes` é uma biblioteca C# independente estruturada sob uma variação pragmática de **Clean Architecture**. O objetivo é manter as regras de domínio e orquestração de prefixos completamente desacopladas de primitivas do Linux, parsing VDF e `System.Diagnostics.Process`.

---

## Regra de Dependência e Mapa Mental

```text
+---------------------------------------------------------------+
|                         Core (Negócio)                        |
|  ProtonPrefixManager  -->  ProtonPrefix  -->  CommandBuilder  |
|  ProtonEnvironmentBuilder                                     |
+-------------------------------+-------------------------------+
                                | depende de contratos do Domain
                                v
+---------------------------------------------------------------+
|                    Domain (Contratos & Dados)                 |
|  Models (records imutáveis) | Options | Enums | Exceptions    |
|  Abstractions (IProcessRunner, IProtonDiscovery, ...)         |
+-------------------------------^-------------------------------+
                                | implementa contratos do Domain
+-------------------------------+-------------------------------+
|             Infrastructure (Mundo Externo / Linux)            |
|  Execution (CommandBuilder, CommandLineParser, ProcessRunner) |
|  Discovery (SteamInstallationScanner, ProtonBuildScanner)     |
|  Inspection (PrefixLayoutDetector, Validator, MetadataReader) |
|  Linux (LinuxSyscalls, LinuxProcMonitor, LinuxPathUtilities)  |
|  Parsing (VdfParser)                                          |
+---------------------------------------------------------------+
```

> **Regra de Ouro:** O `Domain` tem **zero** dependências de `Core` ou `Infrastructure`. O `Core` expressa o ciclo de vida e políticas de execução contra as abstrações do `Domain` (`IProcessRunner`, `IProtonDiscovery`, `IPrefixInspector`). A `Infrastructure` concentra todo contato com o Linux (`libc`, `/proc`, symlinks, disco, VDF e `Process`).

---

## Mapa de Pastas e Camadas

| Pasta | Camada | Responsabilidade | Arquivos Principais |
| :--- | :--- | :--- | :--- |
| `Domain/Models/` | Domain | Snapshots de dados imutáveis (`record`) | `CommandConfig`, `ProtonInstallation`, `ProtonPrefixInfo`, `ProtonPrefixLayout`, `ProtonProcessResult`, `SteamInstallation`, `SteamRuntimeInstallation` |
| `Domain/Options/` | Domain | Opções imutáveis (`init`) | `PrefixOptions`, `PrefixInitializeOptions`, `ProtonLaunchOptions`, `ProtonPrefixManagerOptions` |
| `Domain/Abstractions/` | Domain | Portas para inversão de dependência | `IProcessRunner`, `IProtonDiscovery`, `IPrefixInspector` |
| `Domain/Enums/` | Domain | Vocabulário tipado do domínio | `ProtonVerb`, `ProtonExecutionBackend`, `PrefixArchitecture`, `PrefixLayoutKind`, `ProtonFlavor`, `SteamLinuxRuntimeKind` |
| `Domain/Exceptions/` | Domain | Erros específicos do domínio | `ProtonPrefixException`, `ProtonInstallationException`, `ProtonProcessException`, `PrefixInUseException` |
| `Core/Prefixes/` | Core | Orquestração e ciclo de vida de prefixos | `IProtonPrefixManager`, `ProtonPrefixManager` (`.Listing.cs`, `.Lifecycle.cs`), `ProtonPrefix` (`.Environment.cs`, `.Execution.cs`, `.Lifecycle.cs`, `.Proton.cs`) |
| `Core/Environment/` | Core | Montagem de variáveis Proton/Wine | `ProtonEnvironmentBuilder` |
| `Infrastructure/Execution/` | Infrastructure | Builder fluente e execução de processos | `CommandBuilder`, `CommandLineParser`, `ProcessRunner` |
| `Infrastructure/Discovery/` | Infrastructure | Scanners de Steam, SLR, UMU e Proton | `ProtonDiscovery`, `SteamInstallationScanner`, `ProtonBuildScanner` |
| `Infrastructure/Inspection/` | Infrastructure | Detecção de layout e validação | `PrefixInspector`, `PrefixLayoutDetector`, `PrefixLayoutValidator`, `PrefixMetadataReader` |
| `Infrastructure/Linux/` | Infrastructure | Integração nativa com o Linux | `LinuxSyscalls`, `LinuxProcMonitor`, `LinuxPathUtilities` |
| `Infrastructure/Parsing/` | Infrastructure | Parser Valve KeyValues | `VdfParser` |

---

## Pipeline de Execução (Passo a Passo)

1. **Entrada (`Core/Prefixes/ProtonPrefix.Execution.cs`):** O chamador aciona `RunAsync` ou `RunInPrefixAsync` passando `ProtonLaunchOptions`.
2. **Resolução do Backend (`ProtonPrefix.Environment.cs` e `Execution.cs`):**
   - Localiza o Steam Linux Runtime (`FindRuntime`) e/ou `umu-run` (`DiscoverUmuLauncher`).
   - Monta o dicionário de ambiente via `ProtonEnvironmentBuilder.Build(...)`, removendo sockets `DBUS_SESSION_BUS_ADDRESS` inexistentes e aplicando `WINEDLLOVERRIDES`, `WINEARCH`, `PROTON_LOG` e variáveis customizadas.
   - Escolhe **uma** estratégia de execução: `UMU` (`umu-run`), `Steam Linux Runtime` (`_v2-entry-point` / `run.sh`) ou `proton` direto.
3. **Montagem do Comando (`Infrastructure/Execution/CommandBuilder.cs`):**
   - Configura diretório de trabalho, ambiente isolado, timeout, executável e argumentos.
   - Se `LaunchCommandTemplate` estiver preenchido, `ApplyLaunchTemplate` tokeniza via `CommandLineParser`, move atribuições `CHAVE=VALOR` iniciais para o ambiente e expande `%command%` (ou anexa argumentos ao final).
   - Gera um `CommandConfig` imutável e aplica `ProtonLaunchOptions.TransformCommand` se fornecido (por exemplo, para envolver em sandbox `bwrap`).
4. **Execução e Cancelamento (`Infrastructure/Execution/ProcessRunner.cs`):**
   - `ProcessRunner.RunAsync(config, cancellationToken)` instancia `ProcessStartInfo` e `System.Diagnostics.Process` localmente em um bloco `using`.
   - Lê `stdout` e `stderr` redirecionados em paralelo com `WaitForExitAsync` para evitar *deadlocks* de pipe.
   - Em caso de cancelamento ou timeout, `TerminateProcessTreeAsync` coleta os PIDs descendentes em `/proc`, envia `SIGTERM` (dando 2s para o `wineserver` descarregar os hives), chama `process.Kill(entireProcessTree: true)` e envia `SIGKILL` a descendentes destacados.

---

## Decisões de Segurança e Robustez

- **Sem invocação via Shell (`UseShellExecute = false`):** Os argumentos vão diretamente em `ProcessStartInfo.ArgumentList`, preservando espaços, aspas e caracteres especiais intactos.
- **Proteção contra *Symlink Escape* (`PrefixLayoutValidator.cs`):** Resolve os alvos reais de `pfx` e `drive_c` e garante que permaneçam dentro de `RootPath` / `WinePrefixPath` antes de validar ou remover diretórios.
- **Proteção de Diretórios Raiz (`ProtonPrefixManager.Lifecycle.cs`):** Recusa criar ou excluir `/`, `PrefixesRootPath` ou prefixos cuja raiz seja um symlink.
- **Detecção de Processos em Uso (`LinuxProcMonitor.cs`):** Inspeciona `/proc/<pid>/environ` em busca de `WINEPREFIX` e `STEAM_COMPAT_DATA_PATH` para impedir exclusões acidentais sem `stopRunningProcesses: true`.

---

## Guia de Leitura (Ordem Recomendada de Estudo)

Se você voltar a estudar este código no futuro, siga esta ordem:

1. **`Domain/Models/CommandConfig.cs` e `ProtonPrefixInfo.cs`** — entenda os contratos imutáveis de entrada e saída.
2. **`Domain/Abstractions/IProcessRunner.cs`, `IProtonDiscovery.cs` e `IPrefixInspector.cs`** — veja as fronteiras entre `Core` e `Infrastructure`.
3. **`Core/Prefixes/ProtonPrefixManager.cs` (`.Listing.cs` e `.Lifecycle.cs`)** — entenda listagem, criação e remoção segura de prefixos.
4. **`Core/Prefixes/ProtonPrefix.Execution.cs` e `Core/Environment/ProtonEnvironmentBuilder.cs`** — acompanhe como opções viram um `CommandConfig`.
5. **`Infrastructure/Execution/CommandBuilder.cs`, `CommandLineParser.cs` e `ProcessRunner.cs`** — veja expansão de `%command%`, sandbox wrapping e encerramento da árvore de processos.
6. **`Infrastructure/Inspection/` e `Infrastructure/Discovery/`** — explore detecção de layout, validação anti-*escape* e leitura de manifests `.vdf`.
7. **`Infrastructure/Linux/`** — consulte os detalhes de `/proc` e syscalls `libc` (`ioctl` casefold e `kill`).
