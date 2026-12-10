# Kaizen.ProtonPrefixes

[🇺🇸 Read in English](./README.md) · [Arquitetura (pt-BR)](./ARCHITECTURE.pt-BR.md) · [Architecture (EN)](./ARCHITECTURE.md)

Biblioteca **.NET 10 / C#** independente para descobrir instalações do Steam, Steam Linux Runtimes, UMU (`umu-run`) e Proton no Linux, gerenciar todo o ciclo de vida de prefixos Proton/Wine e executar processos Windows/Linux com isolamento de ambiente, expansão de `%command%`, suporte a sandbox e cancelamento limpo de árvore de processos.

---

## Principais Recursos

- **Zero dependência obrigatória de runtime externo:** Funciona diretamente com builds do Proton (`DirectProton`), envolve automaticamente no Steam Linux Runtime (`Scout`, `Soldier`, `Sniper`, `SteamRt4`, `SteamRt4Arm64`) quando disponível, ou delega para o `umu-run` (`UmuLauncher`) — configurável globalmente ou por chamada.
- **Descoberta de Steam e Proton:** Escaneia instalações Steam tradicionais e Flatpak, lê `libraryfolders.vdf`, `toolmanifest.vdf` e `compatibilitytool.vdf`, classifica `ProtonFlavor` (`OfficialValve`, `GeProton`, `Custom`) e detecta suporte 32-bit (`SupportsWin32`).
- **Inspeção e Segurança de Prefixos:** Detecta layouts `ProtonCompatData` (`pfx/`), `SymlinkedProton` (`pfx -> .`) e `TraditionalWine`, lê arquitetura em `system.reg` e `config_info`, ativa `FS_CASEFOLD_FL` no `drive_c` vazio e bloqueia *symlink escapes* para fora do prefixo.
- **Execução baseada em Builder:** Separa a configuração imutável (`CommandConfig`) e a montagem fluente (`CommandBuilder`) da execução real (`ProcessRunner`), garantindo que `System.Diagnostics.Process` seja criado e descartado apenas dentro do `RunAsync`.
- **`%command%` estilo Steam e Sandbox:** Faz parsing de argumentos com aspas/escapes via `CommandLineParser`, expande `%command%` e variáveis `CHAVE=VALOR` iniciais via `ApplyLaunchTemplate`, e envolve comandos em sandboxes externos (`bwrap`, `firejail`, `gamescope`, etc.) via `WrapWith` ou `ProtonLaunchOptions.TransformCommand`.
- **Cancelamento sem processos órfãos:** Ao acionar `CancellationToken` ou atingir `Timeout`, envia `SIGTERM` para os descendentes e processo raiz, aguarda até 2s para o `wineserver` descarregar o registro e escala para `Process.Kill(entireProcessTree: true)` + `SIGKILL` nos descendentes remanescentes.

---

## Visão Geral dos Namespaces

| Namespace | Responsabilidade |
| :--- | :--- |
| `Kaizen.ProtonPrefixes.Domain.Models` | `records` imutáveis (`CommandConfig`, `ProtonInstallation`, `ProtonPrefixInfo`, `ProtonPrefixLayout`, `ProtonProcessResult`, `SteamInstallation`, `SteamRuntimeInstallation`). |
| `Kaizen.ProtonPrefixes.Domain.Options` | Opções de configuração (`ProtonPrefixManagerOptions`, `PrefixOptions`, `PrefixInitializeOptions`, `ProtonLaunchOptions`). |
| `Kaizen.ProtonPrefixes.Domain.Abstractions` | Contratos de inversão de dependência (`IProcessRunner`, `IProtonDiscovery`, `IPrefixInspector`). |
| `Kaizen.ProtonPrefixes.Domain.Enums` | Enums tipados (`ProtonVerb`, `ProtonExecutionBackend`, `PrefixArchitecture`, `PrefixLayoutKind`, `ProtonFlavor`, `SteamLinuxRuntimeKind`). |
| `Kaizen.ProtonPrefixes.Domain.Exceptions` | Exceções de domínio (`ProtonPrefixException`, `ProtonInstallationException`, `ProtonProcessException`, `PrefixInUseException`). |
| `Kaizen.ProtonPrefixes.Core.Prefixes` | Orquestração de negócio (`IProtonPrefixManager`, `ProtonPrefixManager`, `ProtonPrefix`). |
| `Kaizen.ProtonPrefixes.Core.Environment` | Montagem de variáveis de ambiente (`ProtonEnvironmentBuilder`). |
| `Kaizen.ProtonPrefixes.Infrastructure.Execution` | `CommandBuilder`, `CommandLineParser`, `ProcessRunner`. |
| `Kaizen.ProtonPrefixes.Infrastructure.Discovery` | `ProtonDiscovery` (scanners de Steam, SLR, Proton e UMU). |
| `Kaizen.ProtonPrefixes.Infrastructure.Inspection` | `PrefixInspector` (detecção de layout, validação e leitura de metadados). |

---

## Guia Rápido de Uso

### 1. Configurar o `ProtonPrefixManager` e Descobrir Protons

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

### 2. Criar e Inicializar um Prefixo

```csharp
using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));

ProtonPrefix prefix = await manager.CreateAsync(new PrefixOptions
{
    Name = "MeuJogo",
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

### 3. Executar Jogos e Ferramentas Dentro do Prefixo

Use `RunAsync` para lançar jogos/instaladores (`waitforexitandrun` por padrão) e `RunInPrefixAsync` para ferramentas rápidas em um prefixo já inicializado (`runinprefix`):

```csharp
// Lançar um jogo
ProtonProcessResult gameResult = await prefix.RunAsync(
    executable: "/mnt/games/MeuJogo/game.exe",
    arguments: ["-windowed"],
    options: new ProtonLaunchOptions
    {
        WorkingDirectory = "/mnt/games/MeuJogo",
        InstallPath = "/mnt/games/MeuJogo",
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

// Executar ferramenta nativa do Wine dentro do prefixo
ProtonProcessResult cfgResult = await prefix.RunInPrefixAsync("winecfg", cancellationToken: cancellationToken);
```

---

## Backends de Execução: Proton Direto, SLR e UMU

O `Kaizen.ProtonPrefixes` funciona **independente do UMU** e também suporta **`umu-run`**, podendo alternar por chamada via `ProtonLaunchOptions.ExecutionBackend`:

| Backend | Comportamento |
| :--- | :--- |
| `ProtonExecutionBackend.Auto` *(padrão)* | Usa **Steam Linux Runtime + Proton** quando exigido e disponível; se o SLR não for encontrado e o `umu-run` estiver instalado, usa **UMU**; caso contrário, executa o **Proton diretamente**. |
| `ProtonExecutionBackend.DirectProton` | Executa `<proton>/proton` diretamente (com SLR se `UseSteamRuntimeIfAvailable = true`, ou Proton puro se `false`). Não precisa de `umu-run`. |
| `ProtonExecutionBackend.UmuLauncher` | Força a execução via `umu-run` (`GAMEID`, `UMU_ID`, `STORE`, `PROTONPATH`, `WINEPREFIX`). Lança `ProtonInstallationException` se `umu-run` não for encontrado. |

Você pode combinar ambos no mesmo prefixo (ex.: `DirectProton` para abrir `winecfg` e `UmuLauncher` para rodar o jogo). Operações utilitárias como `ConvertToWindowsPathAsync`, `ConvertToLinuxPathAsync` e `DestroyProtonFilesAsync` forçam `DirectProton` sem SLR para responder rapidamente.

---

## Templates `%command%`, Argumentos do Usuário e Sandbox

### Uso isolado: `CommandBuilder` + `CommandConfig` + `ProcessRunner`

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

### Envolvendo em Sandbox (`bwrap`, `firejail`, `gamescope`) + `%command%`

O `CommandBuilder` oferece:
- `ApplyLaunchTemplate(string? template)`: tokeniza aspas e escapes via `CommandLineParser`, extrai variáveis `CHAVE=VALOR` iniciais para `EnvironmentVariables`, expande `%command%` no comando envolvido, ou anexa os argumentos ao final caso `%command%` não seja informado.
- `WrapWith(string wrapperFileName, params string[] wrapperArguments)`: envolve o comando atual dentro de um executável externo.
- `AddCommand(CommandConfig command)`: injeta um `CommandConfig` existente dentro de outro builder.

Dentro de `ProtonPrefix.RunAsync`, combine `LaunchCommandTemplate` e `TransformCommand`:

```csharp
ProtonProcessResult result = await prefix.RunAsync(
    executable: "/mnt/games/MeuJogo/game.exe",
    arguments: ["--from-launcher"],
    options: new ProtonLaunchOptions
    {
        // Campo de opções de inicialização estilo Steam configurado pelo usuário
        LaunchCommandTemplate = "MANGOHUD=1 gamemoderun %command% -dx11 \"--profile=Main Save\"",

        // Camada externa opcional de sandbox (mantém Domain desacoplado de Infrastructure)
        TransformCommand = cmd => new CommandBuilder(cmd)
            .WrapWith("bwrap", "--unshare-net", "--ro-bind", "/", "/", "--")
            .Build()
    },
    cancellationToken: cancellationToken);
```

---

## Inspeção, Conversão de Caminhos e Ciclo de Vida

```csharp
// Inspecionar layout, validade, arquitetura e processos ativos
ProtonPrefixInfo info = await prefix.GetInfoAsync(cancellationToken);

// Converter caminhos entre Linux e Wine/Windows
string winPath = await prefix.ConvertToWindowsPathAsync("/home/user/mod.exe", cancellationToken);
string linuxPath = await prefix.ConvertToLinuxPathAsync(@"C:\windows\system32", cancellationToken);

// Atualizar/trocar versão do Proton do prefixo
await prefix.ChangeProtonAsync(newProton, upgradeIfInitialized: true, cancellationToken);

// Encerrar processos ativos e deletar com segurança
if (prefix.HasActiveProcesses())
{
    await prefix.StopProcessesAsync(force: false, cancellationToken);
}

await manager.DeleteAsync(prefix, stopRunningProcesses: true, cancellationToken);
```

---

## Tratamento de Erros

Todas as exceções de domínio herdam de `ProtonPrefixException`:

- `ProtonInstallationException`: build Proton ausente/inválido ou `umu-run` solicitado e não encontrado.
- `PrefixInUseException`: operação destrutiva (`DeleteAsync` com `stopRunningProcesses: false` ou `DestroyProtonFilesAsync`) tentada enquanto há processos ativos no prefixo (`ActiveProcessIds`).
- `ProtonProcessException`: falha ao iniciar o processo, timeout ou código de saída diferente de zero (`ExitCode`, `StandardOutput`, `StandardError`).
- `ProtonPrefixException`: erros base de validação, sistema de arquivos ou falta de suporte Win32.

---

## Injeção de Dependência (DI) e Testes

Registre as interfaces no container de DI da sua aplicação:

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

Para executar a suíte de testes a partir da raiz do repositório:

```bash
dotnet run --project Kaizen.ProtonPrefixes.Tests/Kaizen.ProtonPrefixes.Tests.csproj
```
