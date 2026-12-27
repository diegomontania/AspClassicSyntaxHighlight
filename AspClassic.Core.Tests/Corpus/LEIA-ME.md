# Corpus de testes

Arquivos `.asp` que alimentam o `CorpusTests`. Todos foram escritos à mão para
este projeto.

| arquivo | o que cobre |
|---|---|
| `sample-simple` | bloco dentro de `<% %>` e HTML no meio |
| `sample-segments`, `sample-html-if` | bloco que abre em um `<% %>` e fecha em outro |
| `sample-mismatch`, `sample-malformed` | código com bloco trocado ou sem fechamento |
| `sample-class` | `Class`, `Property`, `If` de uma linha e continuação com `_` |
| `sample-nested` | laços aninhados, `Select Case`, `ElseIf`, `While` e `With` |
| `sample-script` | `<script>` de JavaScript, `<style>` e `<script runat="server">` |
| `sample-errors` | comentários, `Rem`, strings com palavra-chave e `On Error Resume Next` |

## O `.golden`

Uma linha por região VBScript, no formato `Kind linhaInicio-linhaFim`, na ordem
em que as regiões começam. O golden cobre só `ParseResult.Regions`; `HtmlRegions`
e `JsRegions` têm testes próprios.

O resultado esperado é escrito à mão, lendo o `.asp`. Gerá-lo com o próprio
parser só provaria que ele concorda consigo mesmo.

## Ao acrescentar arquivos

- Um `.asp` sem o `.golden` correspondente quebra o teste: crie os dois.
- Escreva o exemplo do zero, em UTF-8 sem BOM. Não use código de sistemas reais,
  nem mascarado.
