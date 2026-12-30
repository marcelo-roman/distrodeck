<img src="docs/images/logo.svg" alt="" width="96">

# Distrodeck

[English](README.md) · **Português**

App para Windows 11 que monitora, faz backup e gerencia distribuições WSL.

[![CI](https://github.com/marcelo-roman/distrodeck/actions/workflows/ci.yml/badge.svg)](https://github.com/marcelo-roman/distrodeck/actions/workflows/ci.yml)
[![Versão](https://img.shields.io/github/v/release/marcelo-roman/distrodeck?label=vers%C3%A3o)](https://github.com/marcelo-roman/distrodeck/releases/latest)
[![Microsoft Store](https://img.shields.io/badge/Microsoft_Store-Distrodeck-blue)](https://apps.microsoft.com/detail/9N5KKPGDDBL4)
[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue)](LICENSE)

## Recursos

- **Consumo:** memória e CPU por programa, projeto e container, com nomes e logos conhecidos. Dali você encerra, para, lê os logs ou abre a pasta. Horas sem uso nos últimos 7 dias.
- **Cópia de arquivos:** criptografada e incremental, para uma pasta, como a de outro disco. Restaura um arquivo, uma pasta ou tudo.
- **Backups:** uma ou mais distribuições inteiras, com agendamento. Cada backup é relido antes de apagar os antigos.
- **Limpeza:** caches, `node_modules` de projetos parados, arquivos `Zone.Identifier` e o disco virtual.
- **Containers:** inicia, para e mostra os logs dos containers do Docker, do Podman e do WSL.
- **Perfis:** troca os limites de memória e processadores do WSL, a rede e quando ele devolve memória.
- **Diagnóstico:** verifica DNS, relógio, interoperabilidade, Docker, observação de arquivos e espaço em disco. Corrige relógio, interoperabilidade, Docker e observação de arquivos.
- **Distribuições:** criar, clonar, abrir, reiniciar, parar, exportar, importar, mover, aumentar o disco e excluir. Cada uma pode ter uma anotação e iniciar com o Windows. As do Docker Desktop, Rancher Desktop e Podman são protegidas.
- **Repositórios:** branch, linguagens e último uso de cada repositório Git. Abre no editor, no terminal ou no navegador. Uma sessão inicia juntos os containers, os comandos e o editor. Ao encerrar, o que ela iniciou é parado.
- **Ferramentas:** instala, atualiza e remove Docker, kubectl, Node.js, Go, .NET, Terraform e outras. Funciona com `apt`, `dnf`, `pacman`, `zypper` e `apk`.
- **Atualizações:** novas versões do app, do WSL, das ferramentas e dos pacotes da distribuição, em uma página.
- **Terminal:** dentro da janela, com a fonte e as cores do seu Windows Terminal, abas, busca e os logs dos containers e do sistema. Ctrl+J abre.
- **Auditoria:** o que foi feito, quando, por quem e com que resultado. Filtros e exportação para CSV.
- **Resiliência:** quando o WSL trava, o app não trava. Ele avisa, continua mostrando a última leitura e pode reiniciar o WSL.
- **Atalhos:** portas, comandos salvos e aliases. Ctrl+K busca comandos, repositórios e páginas.

A interface está em inglês e em português do Brasil. Segue o idioma e o tema do Windows, ou os escolhidos em Configurações.

Comandos e aliases usam o shell do usuário: `bash`, `zsh`, `sh`, `dash`, `ash`, `ksh`, `mksh` ou `fish`. Em outros shells, os comandos rodam no `bash` e os aliases não estão disponíveis.

## Quando ele inicia o WSL

- **Monitoramento:** nunca.
- **Páginas e ações:** pergunta antes de iniciar uma distribuição parada. Consumo e Portas são lidos antes só se ela já estiver ligada e a janela estiver em uso.
- **Iniciar com o Windows:** inicia as distribuições que você escolher, uma vez, quando o app abre.
- **Backup automático:** inicia o WSL quando o backup está no prazo e o WSL está desligado.
- **Cópia automática de arquivos:** só roda com a distribuição ligada.

## Instalação

Requer Windows 11 e WSL 2. Os comandos rodam no terminal do app, ou no que você escolher: Windows Terminal, WezTerm, Alacritty ou Console do Windows.

**[Microsoft Store](https://apps.microsoft.com/detail/9N5KKPGDDBL4)**, ou `winget install 9N5KKPGDDBL4 --source msstore`. Assinado pela Microsoft e atualizado pela Store. Ele [difere em alguns pontos](docs/architecture.pt-BR.md#pacote-da-microsoft-store) do app do instalador.

**Instalador:** baixe na [versão mais recente](https://github.com/marcelo-roman/distrodeck/releases/latest): `x64` para a maioria dos computadores, `arm64` para Windows em ARM.
Não exige permissão de administrador.

Os instaladores não são assinados: o Windows pode mostrar um aviso do SmartScreen. Os hashes estão em `SHA256SUMS.txt`.

Opcionais:

- [VS Code](https://code.visualstudio.com/), VS Code Insiders, Cursor, Windsurf, VSCodium ou Zed, para abrir repositórios
- [PowerShell 7](https://learn.microsoft.com/pt-br/powershell/scripting/install/installing-powershell-on-windows), para comandos do Windows. Sem ele, rodam no Windows PowerShell.

## Política de assinatura de código

O pacote da [Microsoft Store](https://apps.microsoft.com/detail/9N5KKPGDDBL4) é assinado pela Microsoft. Os instaladores não são assinados: a [SignPath Foundation](https://signpath.org), que assina código aberto de graça, pede um projeto mais conhecido. O projeto vai se inscrever de novo.

O que é assinado, como, e quem aprova: [política de assinatura de código](docs/code-signing.pt-BR.md).

## Privacidade

- Sem conta. Estatísticas anônimas de uso só se você disser sim, e você pode ver [tudo o que é enviado](docs/privacy.pt-BR.md).
- Configurações e histórico ficam em `%APPDATA%\Distrodeck`, ou em `%USERPROFILE%\.distrodeck` no pacote da Microsoft Store. As senhas são criptografadas pelo Windows para o seu usuário.
- As cópias de arquivos vão só para o destino que você escolher.
- Uma vez por dia, o app consulta no GitHub o número da versão mais recente. Não envia nada sobre você, e pode ser desligado em Configurações. O pacote da Microsoft Store não consulta: é a Store que o atualiza.
- As páginas Ferramentas e Atualizações consultam no GitHub e nos sites das ferramentas as versões mais recentes. Nada é instalado sem um clique.
- O histórico de auditoria fica no seu computador, pelo número de dias escolhido em Configurações. Ele inclui o texto dos comandos que você roda pelo app.
- No primeiro uso, a cópia de arquivos baixa uma versão fixa do [restic](https://restic.net) e confere o hash.

## Documentação

- [Arquitetura](docs/architecture.pt-BR.md): camadas, decisões, fluxos e limites
- [Como contribuir](CONTRIBUTING.pt-BR.md): compilar, testar e enviar uma mudança
- [Publicação de versões](docs/releasing.pt-BR.md)
- [Segurança](SECURITY.pt-BR.md)
- [Histórico de mudanças](CHANGELOG.pt-BR.md)

## Licença

[MIT](LICENSE). As licenças dos [componentes incluídos](installer/third-party.txt) ficam na pasta `licenses` do app.

Feito por [Marcelo Roman](https://marceloroman.com.br). Projeto independente, sem vínculo com Microsoft, Docker ou Linux Foundation.
