# Arquitetura

[English](architecture.md) · **Português**

O Distrodeck é um app Windows de processo único (.NET 10, WPF). Controla o WSL pelo `wsl.exe` e executa scripts de shell dentro das distribuições.

[Contexto](#contexto) · [Camadas](#camadas) · [Decisões](#decisões) · [Fluxos](#fluxos) · [Dados](#dados) · [Comportamento](#comportamento) · [Limites conhecidos](#limites-conhecidos)

## Contexto

```mermaid
flowchart LR
    user([Usuário]) --> app

    subgraph windows [Windows]
        app[Distrodeck]
        registry[(Registro)]
        vm[Processo vmmemWSL]
        files[("%APPDATA%\Distrodeck<br/>.wslconfig")]
        tools[Editor, Explorer,<br/>diskpart, outros terminais]
        terminal[Terminal embutido<br/>ConPTY + WebView2]
        wsl[wsl.exe]
        wslc[wslc.exe]
    end

    subgraph distro [Distribuição]
        scripts[Scripts de shell]
        docker[Docker ou Podman]
        restic[restic]
    end

    store[("Pasta no Windows")]

    app -->|lista distribuições| registry
    app -->|mede memória e CPU| vm
    app -->|configurações| files
    app -->|abre| tools
    app -->|comandos| wsl
    app -->|containers do WSL| wslc
    app --> terminal
    terminal -->|comandos e logs| wsl
    app -->|versões mais recentes| sites[GitHub e sites<br/>das ferramentas]
    wsl -->|entrada padrão| scripts
    wsl --> docker
    scripts --> docker
    scripts --> restic
    restic -->|cópias criptografadas| store
```

O registro e o processo `vmmemWSL` podem ser lidos sem iniciar o WSL. Tudo o que passa por uma distribuição a inicia.

## Camadas

Portas e adaptadores, com dependências apontando para dentro. As referências entre os projetos garantem a regra: uma dependência errada não compila.

```mermaid
flowchart TD
    App["<b>App</b><br/>telas WPF, ícone da bandeja, raiz de composição"]
    Presentation["<b>Presentation</b><br/>view models, textos, agendadores"]
    Infrastructure["<b>Infrastructure</b><br/>adaptadores: wsl.exe, registro, arquivos, Docker"]
    Application["<b>Application</b><br/>casos de uso e portas"]
    Domain["<b>Domain</b><br/>entidades e regras, sem E/S"]

    App --> Presentation
    App --> Infrastructure
    Presentation --> Application
    Infrastructure -->|implementa as portas| Application
    Application --> Domain
```

| Projeto | Contém | Não pode conter |
| --- | --- | --- |
| `Distrodeck.Domain` | Entidades, validação, regras de diagnóstico, detecção de ociosidade | E/S |
| `Distrodeck.Application` | Casos de uso e as portas de que precisam | Windows, `wsl.exe`, WPF |
| `Distrodeck.Infrastructure` | Implementações das portas, scripts, leitura das saídas | Regras, textos da interface |
| `Distrodeck.Presentation` | View models, `Strings.resx`, confirmações, backup e cópia automáticos | Tipos do WPF |
| `Distrodeck.App` | Telas, diálogos, ícone da bandeja, `App.xaml.cs` | Regras |

### Pastas

Em cada projeto, os arquivos ficam em pastas por funcionalidade, e o namespace segue a pasta. Domain, Application e Presentation usam os mesmos nomes de funcionalidade:

| Funcionalidade | Domain | Application | Presentation |
| --- | --- | --- | --- |
| `Activity` | Processos, que programa cada um é, portas | `IActivityGateway` | Páginas Consumo e Portas |
| `Audit` | Registros, ações, resultados | `AuditTrail`, `WslObserver`, `IAuditStore` | Página Auditoria, exportação para CSV |
| `Backups` | | `BackupService`, `IBackupFiles`, o agendamento | Página Backups, `BackupScheduler` |
| `Commands` | Comandos salvos | `CommandService`, `ICommandLauncher` | Página Comandos, `CommandRunner` |
| `Distributions` | Distribuições e seus nomes | `DistributionService`, `TemplateService`, suas portas | Página Distribuições, `DistributionSession`, `DistributionStarter` |
| `Maintenance` | Limpeza e regras de diagnóstico | `IMaintenanceGateway`, `IVirtualDisk`, `IDiskSpace` | Páginas Limpeza e Diagnóstico |
| `Sessions` | O que a sessão de um repositório tem, o que uma aberta iniciou | `WorkSessionService`, `SessionRecords`, `ISessionTerminal` | Ações e formulário da página Repositórios, `SessionTerminal` |
| `Statistics` | | `StatisticsRecorder`, `IStatisticsSender` | A pergunta no Início e a chave em Configurações |
| `Snapshots` | Cópias de arquivos | `SnapshotService`, `ISnapshotGateway`, o agendamento | Página Cópia de arquivos, `SnapshotRunner`, `SnapshotSetup` |
| `Terminals` | | `ITerminalHost`, `ITerminalLooks`, `TerminalTranscript` | Painel do terminal e suas sessões |
| `Tools` | Catálogo, versões, o que pode ser atualizado | `ToolService`, `IToolGateway`, `IVersionFeed` | Página Ferramentas, `ToolJobs`, `ToolInstaller` |
| `Updates` | | `UpdateChecker`, `WslUpdates`, `IReleaseFeed`, `IAppInstaller` | Página Atualizações |
| `VirtualMachine` | Medições, limites, perfis, opções, tempo sem uso | `VmWatcher`, `WslConnection`, `UsageRecorder`, `ProfileService`, tarefas de segundo plano | Página Perfis, `ProfileSwitcher`, `VmOptionsEditor` |
| `Workspaces` | Repositórios, containers, aliases, modelos | `WorkspaceService`, suas portas | Páginas Repositórios e Aliases |

As outras pastas:

| Projeto | Pastas |
| --- | --- |
| `Distrodeck.Application` | `Desktop` (portas para os programas do Windows), `Product` (nome, versão e edição do app), `Settings`, `Errors` (falhas esperadas) |
| `Distrodeck.Presentation` | `Pages` (classes base das páginas e das linhas), `Tables` (colunas, filtros, páginas de linhas), `Shell` (janela, busca, lista de páginas, leitura antecipada), `Home`, `Settings`, `About`, `Dialogs`, `Notifications`, `Common`, `Resources` |
| `Distrodeck.Infrastructure` | Pelo que o adaptador acessa: `Wsl`, `Machine`, `Desktop`, `Settings`, `Statistics`, `Updates` |
| `Distrodeck.App` | `Views`, `Controls`, `Services`, `Terminal` (a página do terminal embutido e sua ponte) |

Uma porta fica ao lado do caso de uso que precisa dela, uma interface por arquivo. Só os pontos de entrada ficam na raiz de um projeto: `DependencyInjection.cs` e `App.xaml`.

`ArchitectureTests` falha quando um projeto referencia a camada errada, um namespace difere da pasta, um arquivo fica solto na raiz de um projeto, ou o código lê o relógio do sistema.

Um view model chama um serviço quando há regra a aplicar. Quando não há, chama a porta diretamente, como `HomeViewModel` faz com `IContainerGateway`.

## Decisões

| Decisão | Por quê | Custo |
| --- | --- | --- |
| **Portas e adaptadores** | `wsl.exe`, registro e disco são lentos, destrutivos ou não existem no Linux. Com substitutos no lugar deles, as regras são testadas em qualquer Linux. | Uma interface por recurso externo. |
| **View models sem WPF** (MVVM) | As páginas são testadas sem abrir janela. | Diálogos e área de transferência exigem interfaces. |
| **Formulários no lugar da página** | Uma pergunta nunca aparece longe da janela. `ShellViewModel` guarda o formulário, e sair da página o cancela. | `ShellWindow.ShowForm` espera em um laço de mensagens aninhado, como `ShowDialog`. |
| **`wsl.exe` como única entrada no WSL** | É a interface pública do WSL e dispensa instalar um agente na distribuição. | A saída é texto e precisa ser interpretada. |
| **Scripts de shell embutidos, pela entrada padrão** | Nada a instalar ou atualizar na distribuição. Uma chamada lê vários dados. Funcionam em `bash` e `sh`. Comandos e aliases do usuário passam pelo shell dele, encontrado por `detect-shell.sh`. | O código shell exige testes próprios e `shellcheck`. O shell lê o script inteiro antes de executá-lo, porque programas como `docker.exe` consomem a mesma entrada. |
| **Valores em base64** | Nomes e caminhos nunca são lidos como código shell. | Os scripts precisam decodificá-los. |
| **VM medida pela lista de processos** | Entrar no WSL para medi-lo o manteria acordado. | Usa `NtQuerySystemInformation`, com posições fixas na estrutura. |
| **Distribuição medida por dentro** | Todas as distribuições dividem uma máquina virtual, então o Windows não consegue separá-las. | Só com a página inicial em uso e a distribuição ligada, porque isso adia o desligamento dela. |
| **A distribuição se desliga sozinha** antes de ser excluída ou para trocar o usuário padrão | O WSL bloqueia todas as distribuições enquanto espera até dez segundos uma delas parar. | Os serviços não param um a um, então só serve para distribuições sem trabalho a perder. O usuário padrão vai para `/etc/wsl.conf`. |
| **Última leitura guardada em `settings.json`** | Repositórios, ferramentas e aliases podem ser consultados com o WSL desligado. | Os dados podem estar desatualizados até a próxima leitura. |
| **O app nunca espera pelo WSL** | O WSL pode travar inteiro. Uma leitura sem resposta faz `WslConnection` perguntar algo trivial ao WSL. Se isso também falha, o WSL está *mudo*: nenhum outro comando começa, as páginas mantêm a última leitura e a janela e a bandeja avisam. Ele é consultado de novo após 10, 20, 40 e depois a cada 60 segundos. | Os comandos que trazem o WSL de volta, `--shutdown` e `--terminate`, precisam de um caminho próprio (`RecoverAsync`). |
| **Poucas leituras por vez** | `ReadingQueue` deixa três entrarem no WSL e divide a resposta das iguais. Uma página só é relida depois de oito vezes o que a leitura dela levou. | Uma página pode esperar a vez. |
| **Páginas lidas antes** | `ReadAhead` lê Consumo e Portas antes de serem abertas: uma por vez, com a janela em uso, a distribuição ligada e o WSL sem carga. | Algumas leituras nunca são vistas. |
| **Containers medidos pelos cgroups** | O kernel já tem os números. O `docker stats` leva dois segundos para dar os mesmos. | O motor ainda é consultado quando um container não tem cgroup conhecido. |
| **Estatísticas só depois de um sim** | Dados de uso ajudam a escolher o que melhorar, e são do usuário. `StatisticsRecorder` só recebe nomes escritos no código-fonte. O instalador pergunta e deixa a resposta em um arquivo, que o app passa para as configurações. Veja [Privacidade](privacy.pt-BR.md). | Os números cobrem só quem aceitou. |
| **restic** na cópia de arquivos | Já resolve criptografia e deduplicação. Versão e hash são fixos. | Um download no primeiro uso. Atualizá-los exige uma nova versão do app. |
| **Arquivos JSON em vez de banco de dados** | Poucos dados e um só processo. A gravação vai para um arquivo temporário, depois renomeado. | O arquivo inteiro é regravado a cada vez. O histórico de auditoria é a exceção: cada ação acrescenta uma linha. |
| **ConPTY com xterm.js** no terminal embutido | O ConPTY é o pseudoterminal do Windows. O xterm.js entende cores, programas de tela cheia e links. | Precisa do WebView2, que vem com o Windows 11. Sem ele, o painel avisa e os comandos podem rodar em outro terminal. |
| **O visual vem do Windows Terminal** | A pessoa já escolheu lá uma fonte com ícones e as cores. O `WindowsTerminalSettings` resolve o perfil da distribuição na mesma ordem: perfil, padrões da pessoa, o que programas como o WSL adicionaram, valores de fábrica. | Imagem de fundo, transparência, suavização do texto e atalhos personalizados não são seguidos. |
| **Ferramentas instaladas dos sites oficiais** | As distribuições costumam trazer versões antigas ou nenhuma. O hash publicado pelos autores é conferido, menos o da AWS CLI, que não tem hash publicado. | Uma receita por ferramenta em `install-tool.sh`. |
| **Auditoria nos serviços** | Quem faz o trabalho o registra, então nenhuma página esquece. Uma ação formada por outras é um registro só. | Os serviços recebem o `AuditTrail`. |
| **Um timer, várias tarefas** | `VmWatcher` mede a cada 5 segundos. Conexão com o WSL, histórico de uso, observação do WSL, estatísticas, verificação de versão, início com o Windows, backup e cópia implementam `IBackgroundJob`, e `BackgroundJobs` os executa após cada medição. A bandeja escuta a mesma medição. | Uma tarefa precisa ser registrada com `AddBackgroundJob`. |
| **Relógio injetado** | Toda classe lê a hora do `TimeProvider`. Agendamentos e validades são testados com um relógio falso. | Um parâmetro a mais no construtor. |
| **Uma operação longa por vez** | Exportar, mover e compactar disputam o mesmo disco. `Notifier` bloqueia a segunda. | Não há fila: o usuário tenta de novo. |
| **Nenhuma falha é silenciosa** | `SplashWindow` cobre o início. Sem a janela principal, `ErrorWindow` mostra a falha, com detalhes para copiar. Se o início falhar, o app é encerrado em seguida. | As falhas exigem um segundo lugar para aparecer, além do `Notifier`. |
| **Cópia de arquivos fora desse bloqueio** | A primeira cópia pode levar horas e não deve impedir o resto. | `SnapshotRunner` tem estado e progresso próprios. |

### Padrões no código

| Padrão | Onde |
| --- | --- |
| Injeção de dependência | `AddApplication`, `AddInfrastructure` e `AddPresentation`, reunidos em `App.xaml.cs`. Serviços e páginas são singletons. `AddBackgroundJob` registra uma tarefa. |
| Factory | `TrayIconFactory` |
| Facade | `SnapshotSetup`: pasta, opções e conexão em uma chamada |
| Strategy | `ICommandLauncher`: um para Linux, um para Linux como administrador, um para Windows |
| Repository | `ISettingsStore`, `IUsageStore`, `IAuditStore` |
| Observer | `IBackgroundJob`, executado por `BackgroundJobs` após cada medição. Eventos de `VmWatcher`, `WslConnection` e `DistributionSession` para a interface |
| Template method | `ListPageViewModel`, e `LiveListPageViewModel` para páginas lidas ao vivo. |

## Fluxos

### Monitoramento

Funciona com a janela fechada. Nunca entra no WSL.

```mermaid
sequenceDiagram
    participant Timer as Timer (5 s)
    participant Watcher as VmWatcher
    participant Monitor as IVmMonitor
    participant Jobs as Tarefas de segundo plano<br/>WslConnection, UsageRecorder, WslObserver,<br/>StatisticsRecorder, UpdateChecker, DistributionStarter,<br/>BackupScheduler, SnapshotRunner
    participant Tray as Ícone da bandeja

    Timer->>Watcher: Tick
    Watcher->>Monitor: Sample
    Monitor-->>Watcher: ligado ou não, núcleos, memória
    Watcher->>Jobs: Sampled
    Watcher->>Tray: Sampled
    opt sem uso além do limite, ou CPU alta por 10 minutos
        Watcher->>Tray: IdleDetected ou BusyDetected
    end
```

### Leitura de uma distribuição

Navegar nunca inicia uma distribuição. As páginas ao vivo só a leem se ela estiver rodando, ou depois que o usuário aceitar iniciá-la.

```mermaid
flowchart TD
    open[Página abre] --> running{Distribuição<br/>rodando?}
    running -->|sim| old{Leitura antiga?}
    old -->|sim| read[Envia script ao wsl.exe]
    old -->|não| show[Mostra os dados atuais]
    running -->|não| message[Sugere Atualizar]
    message -->|Atualizar| confirm{Usuário aceita<br/>iniciar?}
    confirm -->|sim| read
    confirm -->|não| message
    read --> parse[Interpreta a saída] --> show
```

### Instalação ou atualização de uma ferramenta

`ToolJobs` executa uma por vez, em uma aba do terminal, para que a saída possa ser lida e uma senha possa ser digitada.

```mermaid
sequenceDiagram
    participant Page as Página Ferramentas ou Atualizações
    participant Jobs as ToolJobs
    participant Panel as Painel do terminal
    participant Script as Scripts na distribuição
    participant Audit as AuditTrail

    Page->>Jobs: Adiciona
    Jobs->>Panel: Executa em uma aba nova
    Panel->>Script: Prepara como root: pacotes de que a ferramenta precisa
    Panel->>Script: Instala como o usuário: baixa, confere o hash, substitui
    Script-->>Panel: Saída e código de saída
    Jobs->>Audit: Resultado
    Jobs->>Page: Lê as ferramentas de novo depois da última
```

### Backup de uma distribuição

O backup automático só roda com o WSL desligado.

```mermaid
sequenceDiagram
    participant Scheduler as BackupScheduler
    participant Backup as BackupService
    participant Distribution as DistributionService
    participant WSL as wsl.exe
    participant Files as IBackupFiles

    Scheduler->>Backup: Executa (no prazo e WSL desligado)
    Backup->>Distribution: Exporta
    Distribution->>WSL: --terminate
    Distribution->>WSL: --export para arquivo parcial, depois renomeia
    Backup->>Files: Lê o .tar.gz inteiro, confere CRC e tamanho
    alt danificado
        Backup->>Files: Apaga o novo backup
    else válido
        Backup->>Files: Apaga backups automáticos além do limite
    end
```

### Cópia de arquivos

A cópia automática só roda com a distribuição ligada.

```mermaid
sequenceDiagram
    participant Runner as SnapshotRunner
    participant Service as SnapshotService
    participant Script as Scripts na distribuição
    participant Store as Destino

    Runner->>Service: Cria (no prazo e distribuição ligada)
    Service->>Script: Senha e opções pela entrada padrão
    Script->>Script: Exporta os bancos do Docker
    Script->>Store: restic backup (só mudanças, criptografado)
    Script-->>Runner: Progresso, linha a linha
    opt a cada 7 dias
        Service->>Script: Manutenção
        Script->>Store: Mantém 7 diárias, 4 semanais, 6 mensais
        Script->>Store: Verifica as cópias, relendo 2% dos dados
    end
```

## Dados

| Onde | O quê | Proteção |
| --- | --- | --- |
| `%APPDATA%\Distrodeck\settings.json` | Preferências, ordem das colunas, comandos salvos, agendamentos, última leitura, sessões dos repositórios e o que as abertas iniciaram | Texto puro |
| `%APPDATA%\Distrodeck\usage.json` | Horas de uso, 90 dias | Texto puro |
| `%APPDATA%\Distrodeck\audit.jsonl` | Histórico de auditoria, uma linha por ação, 90 dias se não for alterado em Configurações. Inclui o texto dos comandos | Texto puro |
| `%LOCALAPPDATA%\Distrodeck\WebView2` | Cache do terminal embutido, apagado pelo desinstalador | Nenhuma |
| `%APPDATA%\Distrodeck\secrets.json` | Senha das cópias | Criptografado pelo Windows para o usuário (DPAPI) |
| `~/.local/share/distrodeck` | restic e exportações temporárias dos bancos | As exportações são legíveis só pelo usuário do Linux e apagadas após a cópia |
| `%USERPROFILE%\.wslconfig` | Limites do perfil em uso, rede, devolução de memória, tempo sem uso | Versão anterior em `.wslconfig.previous` |

- Segredos vão aos scripts pela entrada padrão, nunca em uma linha de comando.
- Sem a senha, as cópias não podem ser lidas. O app não consegue recuperá-la.
- Distribuições do Docker Desktop, Rancher Desktop e Podman são listadas, mas não podem ser alteradas.
- Excluir, sobrescrever e desligar pedem confirmação nos view models. Os serviços não perguntam.

## Pacote da Microsoft Store

O mesmo código roda a partir do instalador e de um pacote MSIX. `PackageIdentity` é o único lugar que pergunta ao Windows qual dos dois é. `AddInfrastructure` escolhe os adaptadores pela resposta, e as páginas a leem em `AppEdition`.

| | Instalador | Pacote | Por quê |
| --- | --- | --- | --- |
| Dados | `%APPDATA%\Distrodeck` | `%USERPROFILE%\.distrodeck` | O Windows apaga o que um pacote grava em `AppData` quando ele é desinstalado, e a senha das cópias iria junto |
| Cópias de distribuições | `%LOCALAPPDATA%\wsl` | `%USERPROFILE%\wsl` | O mesmo, e o WSL não enxerga o `AppData` privado de um pacote |
| Cache do terminal | `%LOCALAPPDATA%\Distrodeck` | `LocalCache` do pacote | O WebView2 ignora o `AppData` privado. Nessa pasta, o cache sai com o pacote |
| Iniciar com o Windows | Chave `Run` do registro | Tarefa de inicialização no manifesto, desligada por padrão | O registro de um pacote é privado. O que o usuário desliga no Gerenciador de Tarefas só pode ser ligado no Windows, então o app oferece abrir as configurações dele |
| Novas versões | Consulta o GitHub e baixa | Ficam com a Store | Regra da Store |
| Compactar o disco virtual | Sim, como administrador | Escondido | A Store recusa apps que pedem permissão de administrador em qualquer função |
| Atualizar o WSL | Um botão | Só mostrado | `wsl --update` pede permissão de administrador |

- Na primeira vez que o pacote abre, `DataImport` copia os dados do instalador, que mantém os dele. Depois disso, cada um segue o seu caminho.
- Os dois dividem a trava de instância única: só um fica aberto por vez.
- Os programas que o app abre, como um editor ou um terminal, rodam fora do pacote e gravam onde sempre gravaram.

## Comportamento

- Mover, compactar, aumentar o disco ou exportar para `.vhdx` desliga todo o WSL: a máquina virtual mantém os discos abertos até parar. Exportar para `.tar.gz` ou `.tar` para só aquela distribuição.
- O limite do disco só aumenta: diminuir poderia cortar arquivos.
- Excluir uma distribuição importada sem copiar também apaga o `.vhdx` dela. É assim que o WSL funciona, e o formulário avisa.
- A pasta dos projetos não pode ser a pasta pessoal nem uma acima dela, porque a limpeza apaga `node_modules` nela.
- A verificação automática de versão nunca baixa nem instala nada. Atualizar o app pela página Atualizações baixa o instalador, confere o hash e fecha o app.
- Uma ferramenta só é atualizada quando o app pode substituí-la, ou pelo programa que a instalou, como `npm`, `nvm` ou `rustup`. A que veio de um pacote é atualizada com os pacotes.
- Fechar uma aba com uma instalação em andamento pede confirmação.
- O terminal embutido só abre links `http` e `https`.
- O WSL ligado ou desligado por outro programa aparece na auditoria como observado.
- Compactar usa o `diskpart` e pede permissão de administrador. O pacote da Microsoft Store não oferece isso.
- Containers MySQL, MariaDB e PostgreSQL em execução são copiados como SQL. Containers parados são copiados como um arquivo por volume. Outros containers em execução com volumes ficam de fora, com aviso.
- Bancos são restaurados como arquivos, para importação manual.
- [`snapshot-excludes.txt`](../src/Distrodeck.Infrastructure/Wsl/Scripts/snapshot-excludes.txt) lista o que fica fora das cópias.
- Aliases são gravados em um arquivo que o shell carrega: `~/.config/aliases.zsh`, `~/.bash_aliases`, `~/.config/fish/conf.d/aliases.fish`, ou `~/.config/aliases.sh` para `sh`, `dash`, `ash`, `ksh` e `mksh`. A versão anterior fica ao lado.
- Um modelo de ambiente guarda aliases e pacotes `apt`. Aplicá-lo nunca altera um alias existente.
- Uma sessão inicia os containers, depois os comandos, depois o editor. Um comando conta como iniciado quando termina sem erro ou ainda está rodando depois de 3 segundos. Um passo que falha impede os seguintes.
- Ao encerrar uma sessão, só o que ela iniciou é parado. Continuam rodando um container que foi iniciado de novo depois disso, também pela própria política de reinício (`restart: always`), e um cujo início o app não conseguiu ler.
- Um container que uma sessão iniciou e que outras sessões abertas usam é parado pela última a encerrar. Um que já estava ligado antes das sessões não é parado por nenhuma.
- Uma sessão termina quando o WSL desliga. A que iniciou containers do WSL, que rodam em outra máquina virtual, termina quando eles também estão desligados.
- Uma sessão é da pasta do repositório. Um repositório renomeado precisa ser configurado de novo.
- Encerrar uma sessão nunca inicia uma distribuição. Os containers de uma distribuição parada ainda podem estar rodando no Docker Desktop, no Rancher Desktop ou em uma máquina do Podman. Enquanto um deles está ligado, uma sessão que iniciou containers continua aberta até a distribuição estar ligada. Para containers do Podman, só a máquina do Podman conta.

## Limites conhecidos

- Com o WSL mudo, só `wsl --shutdown` ou reiniciar o Windows pode trazê-lo de volta. O app oferece o primeiro, e o força.
- Um programa é reconhecido pela linha de comando. O que o app não conhece aparece com o nome do processo.
- O histórico de uso cobre só o tempo em que o app esteve aberto.
- A verificação do backup prova que o arquivo está completo. Não prova que a distribuição inicia a partir dele.
- A cópia automática de arquivos cobre uma distribuição.
- O backup automático espera o WSL desligar. Com as distribuições mantidas ligadas, ele só lembra o usuário.
- Containers do WSL precisam de uma versão do WSL com `wslc.exe`.
- Encerrar uma sessão não interrompe comandos abertos em um terminal fora do app, nem containers criados por um comando, como `docker compose up -d`, a não ser que sejam escolhidos como containers da sessão.
- Quando um container leva mais de 1 minuto para iniciar, o passo falha. Se ele ligar depois, nenhuma sessão o para.
- As sessões de uma distribuição removida não podem ser encerradas. Os containers que elas teriam que parar no Docker Desktop, no Rancher Desktop, em uma máquina do Podman ou no WSL continuam ligados.
- Aliases não funcionam em shells com outra sintaxe, como `tcsh`, `nu` e `rc`. Neles, os comandos rodam no `bash`.
- O app só se atualiza sozinho quando foi instalado pelo instalador. Nos outros casos, a página Atualizações oferece o download.
