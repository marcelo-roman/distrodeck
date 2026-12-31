# Histórico de mudanças

[English](CHANGELOG.md) · **Português**

Formato: [Mantenha um Changelog](https://keepachangelog.com/pt-BR/1.1.0/). Versões: [Versionamento Semântico](https://semver.org/lang/pt-BR/).

## [Não lançado]

### Adicionado

- Você pode instalar e atualizar o lazydocker na categoria Contêineres em Ferramentas.

## [1.3.1] - 2026-12-30

Cada repositório pode ter uma sessão de trabalho, agora também na Microsoft Store.

### Alterado

- A partir desta versão, cada lançamento também vai para a Microsoft Store. O app é o mesmo da 1.3.0.

## [1.3.0] - 2026-12-30

Cada repositório pode ter uma sessão de trabalho.

### Adicionado

- Sessões de trabalho: cada repositório pode ter os containers, os comandos e o editor de que precisa. Ao abrir, eles iniciam nesta ordem. Ao encerrar, só o que a sessão iniciou é parado, também depois de reiniciar o app. Um container que uma sessão iniciou e outras usam é parado pela última a encerrar.

## [1.2.0] - 2026-12-29

O app está pronto para a Microsoft Store.

### Adicionado

- Pacote para a Microsoft Store, para x64 e ARM64. É o mesmo app, mas é a Store que o atualiza, ele nunca pede permissão de administrador, então não compacta o disco virtual, e os dados ficam em `%USERPROFILE%\.distrodeck`. Na primeira vez que abre, ele copia os dados do app do instalador, que não muda.

### Alterado

- O terminal do app fica igual ao Windows Terminal de cada pessoa: fonte, tamanho, cores, cursor, margens e linhas guardadas, lidos do perfil da distribuição. Em Configurações, o tamanho da letra e as linhas guardadas ainda podem ser diferentes.

### Corrigido

- Os ícones de prompts como Oh My Zsh, Powerlevel10k e Starship aparecem no terminal do app quando a fonte do Windows Terminal os tem. Eram quadrados vazios. Os separadores e as linhas aparecem com qualquer fonte.
- Um idioma escolhido em Configurações diferente do idioma do Windows agora vale para a janela inteira. Parte dela continuava no idioma do Windows.
- Desinstalar fecha o app antes. Com a janela fechada e o app na bandeja, o desinstalador parava e não removia nada.

## [1.1.0] - 2026-12-29

O app não para mais quando o WSL para, e a página Consumo é nova.

### Adicionado

- Aviso quando o WSL para de responder, na janela e na bandeja, com botões para tentar de novo e para reiniciá-lo. As páginas continuam mostrando a última leitura, e o app percebe sozinho quando o WSL volta.
- Consumo: programas, projetos e containers em abas, com ordenação, busca e filtros. Os programas têm o logo e um nome conhecido, como Jest, Vite ou PostgreSQL, em vez de `node` ou `MainThread`.
- Consumo: ações para encerrar um programa, abrir a pasta dele ou um terminal nela, copiar o comando, ler os logs de um container e pará-lo.
- Tabelas: arraste uma coluna para mudá-la de lugar, ou use o menu dela ou Ctrl com as setas. A ordem, a ordenação e o número de linhas ficam guardados.
- Repositórios: linguagens mostradas como ícones, descobertas pelos arquivos no Git.
- Estatísticas anônimas de uso, desligadas até você dizer sim. O instalador mostra a política de privacidade e pergunta. Veja [tudo o que é enviado](docs/privacy.pt-BR.md).

### Alterado

- Consumo lê tudo em cerca de 0,6 segundo. Levava quase 3 no mesmo computador, com nove containers.
- Ler os repositórios usa uma fração do tempo de processador de antes.
- Consumo e Portas são lidos antes de você abrir: um de cada vez, só com a janela em uso, e nunca com o WSL ocupado.
- O WSL nunca recebe mais de três leituras ao mesmo tempo, e as iguais são feitas uma vez só.
- Consumo: processos do mesmo programa e projeto são uma linha. *Mostrar cada processo* separa.
- A lista de distribuições que podem ser instaladas fica guardada por uma hora.

### Corrigido

- Um WSL travado não deixa mais páginas carregando para sempre nem erros se acumulando.
- Uma leitura que falha não esvazia mais a página.

## [1.0.0] - 2026-12-28

Primeira versão.

### Adicionado

- Distribuições: criar, clonar, abrir, reiniciar, parar, exportar, importar, mover, aumentar o disco e excluir. Cada uma pode ter uma anotação e iniciar com o Windows.
- Importação de um `.vhdx` sem copiar o arquivo.
- Cópia criptografada de arquivos para uma pasta, com restauração de qualquer arquivo.
- Backups agendados de uma ou mais distribuições inteiras, conferidos e com rotação.
- Memória e CPU por projeto, container e programa.
- Containers do Docker, do Podman e do WSL (`wslc`).
- Portas em escuta e IP da distribuição, limpeza, diagnóstico e perfis de uso.
- Rede, devolução de memória e desligamento por inatividade do WSL.
- Terminal dentro da janela, com abas, busca e os logs dos containers e do sistema. Windows Terminal, WezTerm, Alacritty ou Console do Windows podem ser usados no lugar.
- Ferramentas: instala, atualiza e remove Docker, kubectl, Node.js, Go, .NET, Terraform e outras, com `apt`, `dnf`, `pacman`, `zypper` e `apk`.
- Atualizações do app, do WSL, das ferramentas e dos pacotes da distribuição, em uma página.
- Auditoria: o que foi feito, quando, por quem e com que resultado, com filtros e exportação para CSV.
- Repositórios com branch, linguagem e último uso, comandos salvos e aliases, em tabelas com filtros e páginas.
- Comandos e aliases em `bash`, `zsh`, `sh`, `dash`, `ash`, `ksh`, `mksh` e `fish`.
- Escolha do editor: VS Code, VS Code Insiders, Cursor, Windsurf, VSCodium ou Zed.
- Escolha da pasta dos projetos de cada distribuição.
- Alerta de versão nova. Pode ser desligado em Configurações.
- Interface em inglês e português do Brasil, nos temas claro e escuro. Segue o Windows, ou a escolha em Configurações.
- Instaladores para x64 e ARM64, com o .NET incluído.

[Não lançado]: https://github.com/marcelo-roman/distrodeck/compare/v1.3.1...HEAD
[1.3.1]: https://github.com/marcelo-roman/distrodeck/compare/v1.3.0...v1.3.1
[1.3.0]: https://github.com/marcelo-roman/distrodeck/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/marcelo-roman/distrodeck/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/marcelo-roman/distrodeck/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/marcelo-roman/distrodeck/releases/tag/v1.0.0
