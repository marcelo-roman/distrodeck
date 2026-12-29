# Como contribuir

[English](CONTRIBUTING.md) · **Português**

Relatos de bugs, traduções, documentação e código são bem-vindos, em inglês ou português.

## Antes de começar

- **Bug:** abra uma issue com o formulário de bug.
- **Novo recurso:** abra uma issue antes de escrever código, para combinar a ideia.
- **Problema de segurança:** não abra uma issue. Siga o [SECURITY.pt-BR.md](SECURITY.pt-BR.md).

## Preparação

O app roda no Windows. Compile e teste dentro de uma distribuição WSL ou em qualquer Linux. Você precisa de:

- [SDK do .NET 10](https://dotnet.microsoft.com/download)
- `zsh`, para os testes de aliases. Com `fish`, `ksh` e `mksh` instalados, os testes rodam neles também
- `shellcheck`, para verificar os scripts de shell
- Para executar: Windows 11 com WSL 2, o .NET 10 Desktop Runtime no Windows e `rsync` na distribuição

```bash
dotnet test                  # testes unitários e scripts de shell, em pastas pessoais temporárias
dotnet format                # corrige a formatação
./scripts/check-shell.sh     # verifica os scripts de shell
./scripts/install-dev.sh     # compila e instala no Windows, substituindo o Distrodeck instalado
```

## Enviar uma mudança

1. Faça um fork do repositório e crie um branch a partir de `main`, como `fix/export-path`.
2. Faça uma mudança por pull request. Adicione um teste quando o comportamento mudar.
3. Se os usuários forem notar a mudança, adicione uma linha em `Unreleased` no [CHANGELOG.md](CHANGELOG.md) e em `Não lançado` no [CHANGELOG.pt-BR.md](CHANGELOG.pt-BR.md).
4. Abra o pull request para `main`. O título segue [Conventional Commits](https://www.conventionalcommits.org/pt-br/), em inglês, como `fix: keep the disk path on export`, e vira a mensagem do commit.

O CI precisa passar. Na primeira contribuição, um mantenedor aprova a execução.

## Regras do código

- As dependências apontam para dentro. Veja [Arquitetura](docs/architecture.pt-BR.md).
- Os arquivos ficam em uma pasta por funcionalidade, nunca soltos na raiz de um projeto. Em `src`, o namespace segue a pasta.
- Uma porta fica ao lado do caso de uso que precisa dela, uma interface por arquivo.
- A hora vem do `TimeProvider` injetado, nunca de `DateTime.Now`.
- O que roda com a janela fechada implementa `IBackgroundJob` e é registrado com `AddBackgroundJob`.
- `ArchitectureTests` confere as camadas, as pastas e o relógio.
- Métodos são curtos e fazem uma coisa. Retorne cedo em vez de aninhar. Sem ternários encadeados.
- Comentários só explicam um motivo que o código não mostra.
- Use um padrão de projeto só quando ele remove duplicação ou separa responsabilidades.
- O app nunca inicia o WSL nem o mantém acordado sem que o usuário tenha pedido ou agendado.
- Tudo o que apaga, sobrescreve ou desliga pergunta antes e diz o que será perdido.
- Valores vão aos scripts de shell em base64, nunca como texto puro em um comando. Segredos vão só pela entrada padrão.
- Os textos da interface ficam em `Strings.resx` (inglês) e `Strings.pt-BR.resx`. Um teste falha quando falta um texto em um deles.
- Os documentos têm uma versão em inglês e uma `.pt-BR.md`. Altere as duas.
- Os textos são curtos e diretos: dizem o que acontece, sem adjetivos.
- Código, comentários e commits são em inglês.
- **Nunca teste uma operação destrutiva em uma distribuição importante.** Importe uma descartável.

## Adicionar um idioma

1. Copie `src/Distrodeck.Presentation/Resources/Strings.resx` para `Strings.<idioma>.resx` e traduza os valores. Mantenha marcadores como `{0}`.
2. Em `src/Distrodeck.Infrastructure`, faça o mesmo com `Wsl/Scripts/messages.sh` (`messages.<idioma>.sh`) e `Settings/default-commands.json` (`default-commands.<idioma>.json`).
3. Adicione o idioma a `Languages` em `src/Distrodeck.Presentation/Settings/SettingsViewModel.cs`.
4. Adicione o idioma a `SatelliteResourceLanguages` em `src/Distrodeck.App/Distrodeck.App.csproj`.
5. Adicione o idioma aos testes em `tests/Distrodeck.Tests/Presentation/TextTests.cs` e `tests/Distrodeck.Tests/Infrastructure/LocalizationTests.cs`.

## Licença

As contribuições são licenciadas sob a [Licença MIT](LICENSE). Todos os participantes seguem o [código de conduta](https://www.contributor-covenant.org/pt-br/version/2/1/code_of_conduct/) ([versão adotada, em inglês](CODE_OF_CONDUCT.md)).
