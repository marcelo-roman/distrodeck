# Política de assinatura de código

[English](code-signing.md) · **Português**

**Estado atual:** o pacote da [Microsoft Store](https://apps.microsoft.com/detail/9N5KKPGDDBL4) é assinado pela Microsoft. Os instaladores não são assinados. O projeto se inscreveu na SignPath Foundation, que pediu um mais conhecido, e vai se inscrever de novo. O [workflow de release](../.github/workflows/release.yml) passa a assinar os instaladores assim que houver um certificado.

Com um certificado, os instaladores têm assinatura gratuita fornecida pela [SignPath.io](https://about.signpath.io), certificado da [SignPath Foundation](https://signpath.org). O Windows mostra *SignPath Foundation* como fornecedor.

## O que é assinado

- `Distrodeck.exe` e as bibliotecas do projeto
- O instalador e o desinstalador

Arquivos feitos por outros, como os do .NET, mantêm a assinatura dos donos.

## Como

Só uma tag deste repositório, compilada pelo próprio workflow no GitHub, pode ser assinada. Ninguém assina um arquivo feito no próprio computador. Uma pessoa aprova cada pedido depois de conferir a tag e o resultado dos testes.

| Papel | Quem |
| --- | --- |
| Quem altera e revisa o código | [Marcelo Roman](https://github.com/marcelo-roman) |
| Quem aprova assinaturas | [Marcelo Roman](https://github.com/marcelo-roman) |

## Privacidade

Este programa não transfere informações para outros sistemas em rede, a menos que quem o usa ou instala peça. As exceções são a verificação de novas versões e as estatísticas de uso, que só começam depois de um sim. Veja [Privacidade](privacy.pt-BR.md).

## Conferir um arquivo

No PowerShell, `Get-AuthenticodeSignature <arquivo>` mostra quem assinou. Assinado ou não, todo arquivo de uma release pode ser conferido pelo hash em `SHA256SUMS.txt`, e com:

```bash
gh attestation verify <arquivo> --repo marcelo-roman/distrodeck
```

Para relatar um problema com uma assinatura, use a [política de segurança](../SECURITY.md).
