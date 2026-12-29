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
```

- As notas da versão vêm do `CHANGELOG.md`, em inglês.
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

## Estatísticas

A variável `STATISTICS_KEY` do repositório tem a chave do app no [Aptabase](https://aptabase.com). Sem ela, nem o instalador nem o app perguntam, e nada é enviado. A chave não é segredo: ela está dentro do app que todo mundo baixa. O que pode ser enviado está em [Privacidade](privacy.pt-BR.md).

`scripts/downloads.sh` mostra quantas vezes cada arquivo foi baixado.

## Atestado

Com o repositório público, cada arquivo também recebe um [atestado de build](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations). Para verificar:

```bash
gh attestation verify <arquivo> --repo marcelo-roman/distrodeck
```
