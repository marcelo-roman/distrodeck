# Publicação de versões

[English](releasing.md) · **Português**

As versões seguem o [Versionamento Semântico](https://semver.org/lang/pt-BR/). A tag define a versão: não é preciso alterar o código.

1. Em um pull request, mova os itens de `Unreleased` e `Não lançado` para uma seção com a nova versão e a data, no [CHANGELOG.md](../CHANGELOG.md) e no [CHANGELOG.pt-BR.md](../CHANGELOG.pt-BR.md).
2. Depois do merge, crie a tag em `main` e envie:

   ```bash
   git switch main && git pull
   git tag -a v1.1.0 -m "Distrodeck 1.1.0"
   git push origin v1.1.0
   ```

O [workflow de release](../.github/workflows/release.yml) faz o resto:

```mermaid
flowchart LR
    tag[Tag v*] --> ci[Testes, estilo<br/>e build no Windows]
    tag --> notes[Verifica as notas]
    ci --> installer[Gera instaladores<br/>e .zip x64 e ARM64]
    notes --> installer
    installer --> test[Instala, abre e<br/>desinstala o x64]
    test --> publish[Publica a versão<br/>e SHA256SUMS.txt]
    publish -->|com STORE_CLIENT_ID| store[Envia o pacote<br/>à Microsoft Store]
    publish -->|com WINGET_TOKEN| winget[Abre o pull request<br/>no winget-pkgs]
```

- As notas da versão vêm do `CHANGELOG.md`, em inglês.
- A linha abaixo do título da versão, nos dois changelogs, é o que a Microsoft Store mostra como novidade.
- Uma tag com sufixo, como `v1.1.0-beta.1`, cria uma pré-versão. Sem seção própria, ela usa as notas da versão final ou as de `Unreleased`.
- Nunca mova nem reutilize uma tag. Se uma versão estiver com defeito, publique outra.

## Assinatura

O workflow assina o app, o desinstalador e o instalador quando o repositório tem um certificado na [SignPath](https://signpath.org). Sem ele, gera tudo sem assinatura e o SmartScreen pode mostrar um aviso. Veja a [política de assinatura de código](code-signing.pt-BR.md).

Para ligar:

1. [Inscreva o projeto](https://signpath.org/apply) na SignPath Foundation, gratuita para código aberto. Ela pede autenticação em dois fatores no GitHub e na SignPath, e alguma reputação pública: um projeto novo pode ser recusado, e pode tentar de novo depois. Os [termos](https://signpath.org/terms) são cumpridos pela política de assinatura no README, pelo link para ela em cada release e pela página de privacidade do instalador. Mantenha os três.
2. Na SignPath, crie o projeto `distrodeck`, a política de assinatura `release-signing` e as configurações de artefato `app` e `setup`, a partir dos arquivos em [`installer/signpath`](../installer/signpath). Ligue o projeto ao GitHub como sistema de build confiável.
3. No repositório, crie a variável `SIGNPATH_ORGANIZATION_ID` e o segredo `SIGNPATH_API_TOKEN`.
4. Atualize o texto sobre assinatura no README e na política.

A SignPath recusa um arquivo cujo nome de produto não seja *Distrodeck* ou cuja versão de produto não seja a da release. Os pré-lançamentos não são assinados.

A release passa a esperar duas aprovações na SignPath: a do app e a do instalador. O job falha se algum arquivo ficar sem assinatura válida. Um certificado novo ainda precisa ganhar reputação, então o SmartScreen pode avisar nos primeiros downloads assinados.

## Microsoft Store

O workflow de release envia cada versão à [Store](https://apps.microsoft.com/detail/9N5KKPGDDBL4) quando o repositório tem o segredo `STORE_CLIENT_ID`. Os textos, as imagens e o preço ficam como estão lá: só mudam o pacote e as novidades. Depois vem a certificação da Microsoft, que pode levar dias.

- Sem o segredo, ou em uma pré-versão, os jobs são pulados.
- Uma falha aparece no job. A release continua publicada e o workflow não falha.
- O job apaga um rascunho aberto no Partner Center. Termine ou descarte o seu antes da tag.
- As versões e os hashes do winapp e do msstore são fixos no workflow.

### Como ligar

Nenhuma senha fica guardada: o GitHub assina um token para o job, e o Microsoft Entra só aceita o deste repositório, no ambiente `microsoft-store`, que só uma tag pode usar.

1. No [Partner Center](https://partner.microsoft.com/dashboard/account/v3/tenantmanagement), crie ou associe um locatário do Microsoft Entra. É gratuito.
2. No [Microsoft Entra](https://entra.microsoft.com), dentro desse locatário, registre um aplicativo. Copie a **ID do aplicativo (cliente)** e a **ID do diretório (locatário)**.
3. No aplicativo, abra **Certificados e segredos > Credenciais federadas**, adicione uma do tipo **Outro emissor** e preencha:

   | Campo | Valor |
   | --- | --- |
   | Emissor | `https://token.actions.githubusercontent.com` |
   | Identificador do assunto | `repo:marcelo-roman@195764956/distrodeck@1515758392:environment:microsoft-store` |
   | Público | `api://AzureADTokenExchange` |

4. No Partner Center, em **Gerenciamento de usuários > Aplicativos do Microsoft Entra**, adicione o aplicativo com a função **Desenvolvedor**, a menor que envia versões. O ID do vendedor está em **Configurações da conta > Informações legais**.
5. Rode `./scripts/setup-repository.sh`, que cria o ambiente, e guarde os três identificadores:

   ```bash
   gh secret set STORE_TENANT_ID
   gh secret set STORE_SELLER_ID
   gh secret set STORE_CLIENT_ID
   ```

### À mão

1. Escolha uma versão maior que a última na Store.
2. Confira se `Identity` e `PublisherDisplayName` no manifesto são os de **Gerenciamento de produto > Identidade do produto** no Partner Center.
3. Gere com o SDK do .NET e o [winapp](https://github.com/microsoft/winappcli):

   ```powershell
   winget install Microsoft.winappcli --source winget
   ./scripts/build-package.ps1 -Version 1.3.0
   ```

   Ele deixa `dist/Distrodeck-<versão>-store.msixbundle`, para x64 e ARM64. Para ligar a pergunta sobre estatísticas, ponha antes a chave na variável de ambiente `StatisticsKey`.
4. Experimente. Com o Modo de Desenvolvedor ligado, `Add-AppxPackage -Register publish/msix/x64/AppxManifest.xml` instala a partir da pasta. Feche antes o Distrodeck instalado: só um abre por vez.
5. Envie o `.msixbundle` no [Partner Center](https://aka.ms/submitwindowsapp). Ele não é assinado, porque quem assina é a Store.

Depois de mudar o logo, gere os ícones de novo com `winapp manifest update-assets docs/images/logo.svg --manifest installer/msix/AppxManifest.xml`, e apague o `app.ico` que ele acrescenta.

## winget

Cada versão vai para o [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs) em um pull request. O [`scripts/winget-manifests.sh`](../scripts/winget-manifests.sh) escreve os manifestos, para x64 e ARM64, com os hashes do `SHA256SUMS.txt` da release. Ele recusa uma pré-versão.

O identificador do pacote é definido nesse script. Ele não muda depois da primeira publicação.

### Primeira versão

Ela é enviada à mão:

1. Escreva os manifestos. O script mostra a pasta deles:

   ```bash
   gh release download v1.2.0 --pattern SHA256SUMS.txt --dir dist --clobber
   ./scripts/winget-manifests.sh 1.2.0 dist/SHA256SUMS.txt dist
   ```

2. No Windows, confira os manifestos e instale a partir deles. `wslpath -w <pasta>` mostra o caminho que o Windows usa. O primeiro comando precisa de um terminal como administrador. Feche o Distrodeck antes de instalar: o instalador silencioso para enquanto ele está aberto.

   ```powershell
   winget settings --enable LocalManifestFiles
   winget validate --manifest <pasta>
   winget install --manifest <pasta>
   ```

3. Envie. O [wingetcreate](https://github.com/microsoft/winget-create) pede o login no GitHub, cria o fork do `winget-pkgs` e abre o pull request:

   ```powershell
   winget install Microsoft.WingetCreate --source winget
   wingetcreate submit <pasta>
   ```

4. No pull request, preencha a lista de verificação, aceite o Contributor License Agreement se o bot pedir e acompanhe a validação até o merge.

### Próximas versões

O job `winget` do workflow de release as envia quando o repositório tem o segredo `WINGET_TOKEN`. Crie o segredo depois do merge do primeiro pull request:

1. Na conta que tem o fork, crie um [token de acesso pessoal (classic)](https://github.com/settings/tokens/new) só com o escopo `public_repo`. Um token fine-grained não consegue abrir um pull request no `winget-pkgs`.
2. Guarde com `gh secret set WINGET_TOKEN`.

O `public_repo` permite escrever em todos os repositórios públicos da conta, inclusive neste se a conta puder escrever nele. Uma conta usada só para o fork limita o token ao fork.

Depois que a release é publicada, o job escreve os manifestos, confere se o winget já tem o pacote e abre o pull request a partir de um branch novo do fork. Ele não acompanha o pull request: a validação e a aprovação acontecem no `winget-pkgs`.

- Sem o segredo, ou em uma pré-versão, o job é pulado.
- Uma falha, como um token vencido, aparece no job. A release continua publicada e o workflow não falha.
- Se o job disser que não conseguiu sincronizar o fork, clique em **Sync fork** na página do fork no GitHub e rode o job outra vez. O GitHub recusa a sincronização por um token sem o escopo `workflow` quando o `winget-pkgs` mudou os workflows dele.
- Para tentar de novo, confira se não há um pull request aberto para a versão e rode o job outra vez. Os passos da primeira versão também servem.
- A versão e o hash do wingetcreate são fixos no workflow.

## Estatísticas

A variável `STATISTICS_KEY` do repositório tem a chave do app no [Aptabase](https://aptabase.com). Sem ela, nem o instalador nem o app perguntam, e nada é enviado. A chave não é segredo: ela está dentro do app que todo mundo baixa. O que pode ser enviado está em [Privacidade](privacy.pt-BR.md).

`scripts/downloads.sh` mostra quantas vezes cada arquivo foi baixado.

## Atestado

Com o repositório público, cada arquivo também recebe um [atestado de build](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations). Para verificar:

```bash
gh attestation verify <arquivo> --repo marcelo-roman/distrodeck
```
