# Privacidade

[English](privacy.md) · **Português**

O Distrodeck não tem conta nem anúncios. O que ele sabe sobre o seu computador fica no seu computador, em `%APPDATA%\Distrodeck`, ou em `%USERPROFILE%\.distrodeck` se você o instalou pela Microsoft Store. O pacote da Store copia os dados do app do instalador na primeira vez que abre. Desinstalá-lo deixa essa pasta, que tem a senha das suas cópias: apague-a se não precisar mais dela.

## Estatísticas de uso

Elas ficam **desligadas até você dizer sim**. O instalador pergunta, ou o app pergunta uma vez no Início, e tudo funciona igual com qualquer resposta. Mude de ideia quando quiser em **Configurações > Histórico e dados > Estatísticas anônimas de uso**: ao desligar, o que esperava para ser enviado também é descartado.

Elas respondem a três perguntas: quantas pessoas abrem o app, quais recursos vale a pena melhorar e quais erros acontecem por aí.

### Tudo o que é enviado

| Evento | Detalhes | Exemplo |
| --- | --- | --- |
| `app_opened` | nenhum | |
| `page_opened` | `page`: a página do app | `Activity` |
| `action` | `action`: o que você fez, de uma [lista fixa](../src/Distrodeck.Domain/Audit/AuditEntry.cs); `outcome`: como terminou | `ContainerStopped`, `Succeeded` |
| `wsl_not_responding` | nenhum | |
| `error` | `type`: o tipo do erro, sem a mensagem | `IOException` |

Cada evento também leva o horário, as versões do Distrodeck e do Windows, o idioma do app e um número aleatório que vive na memória e muda sempre que o app abre.

### O que nunca é enviado

Nomes de distribuições, projetos, containers, usuários ou computadores; pastas e arquivos; comandos e o que eles mostram; mensagens de erro; qualquer coisa que você digita; um identificador seu ou do seu computador.

### Para onde vai

Para o [Aptabase](https://aptabase.com), um serviço de código aberto feito para estatísticas com privacidade, em servidores na União Europeia. Ele descobre o país e a região pelo endereço da conexão e não guarda o endereço. Para contar quantas pessoas usaram o app em um dia, transforma o endereço em um código, com um segredo que muda todo dia e depois é apagado: a partir daí, o código não pode ser ligado a você nem a outro dia. Os eventos são guardados por até 5 anos e, como ninguém sabe de quem são, não podem ser apagados um a um. Veja a [política de privacidade](https://aptabase.com/legal/privacy) dele.

O código está em [StatisticsRecorder.cs](../src/Distrodeck.Application/Statistics/StatisticsRecorder.cs) e [AptabaseSender.cs](../src/Distrodeck.Infrastructure/Statistics/AptabaseSender.cs). Um teste falha se um evento faltar nesta página. O app que você compila do código-fonte não tem chave, então não pergunta nem envia nada.

## Outras conexões

| Para | Quando | Por quê |
| --- | --- | --- |
| GitHub | Uma vez por dia, a menos que você desligue o aviso de novas versões; e quando você atualiza. Nunca no pacote da Microsoft Store | Encontrar e baixar novas versões do Distrodeck |
| Os sites das ferramentas | Quando você abre Ferramentas ou Atualizações, e quando instala uma | Encontrar e baixar as versões delas |
| GitHub | Na primeira cópia de arquivos | Baixar o [restic](https://restic.net), que faz as cópias |
| O armazenamento que você escolhe | Quando uma cópia de arquivos roda | Guardar a sua cópia, criptografada |

O GitHub conta quantas vezes cada instalador foi baixado. Esse número é público e não diz nada sobre quem baixou. A Microsoft Store dá ao autor os números dela de instalações e falhas, sob a [política de privacidade da Microsoft](https://privacy.microsoft.com/pt-br/privacystatement).

## Dúvidas

[Abra uma issue](https://github.com/marcelo-roman/distrodeck/issues).
