# AspClassicSyntaxHighlight

[English](README.md) · **Português**

**[Instalar pelo Visual Studio Marketplace](https://marketplace.visualstudio.com/items?itemName=diegomontania.ASPClassicSyntaxHighlight)**

<p align="center"><img src="AspClassic.Vsix/Resources/Icon-128.png" width="128" height="128" alt="Ícone: quatro linhas de código, uma por cor da paleta da extensão, em fundo azul-escuro"></p>

Extensão do Visual Studio para **ASP clássico** (VBScript + HTML). Dá a arquivos `.asp`
o tratamento que o VS 2026 reserva a linguagens de primeira classe — cor, estrutura e
IntelliSense — sem exigir que o código seja migrado.

| | |
|---|---|
| Alvo | VS 2022+ (`[17.0, 19.0)`), `amd64` |
| Versão | [A mais recente no Marketplace](https://marketplace.visualstudio.com/items?itemName=diegomontania.ASPClassicSyntaxHighlight) |
| Licença | MIT |

| Sem a extensão | Com a extensão |
|---|---|
| <img src="docs/without-extension.gif" width="480" alt="VS 2026 num arquivo .asp com o colorizer herdado do WebForms: &lt;% %&gt; em verde e o resto sem cor"> | <img src="docs/with-extension.gif" width="480" alt="O mesmo arquivo .asp com a extensão carregada: palavras-chave, strings, comentários e números coloridos"> |

As duas gravações são o **mesmo arquivo, sem edição**, no VS 2026: à esquerda só o que
o IDE entrega, à direita com a extensão carregada.

## O problema

O VS 2026 não reconhece `.asp` como linguagem. O arquivo abre, mas sai praticamente
morto: sem dobra de blocos, sem marcação de par, sem completion, sem ir-para-definição.
Quem mantém legado ASP trabalha num editor que não entende o que está lendo.

O que existe hoje no VS para esses arquivos é o colorizer herdado do WebForms — que
pinta `<% %>` e mais nada. A dor real está nos dois terços de VBScript: medido em 30
arquivos reais, `VBScript dentro de <% %>` é **66,9% das linhas**, contra 10,4% de HTML,
20,9% de JS de cliente e 1,8% de CSS.

Reescrever o legado não é opção. A extensão existe para tornar o editor utilizável
sobre o código que já está em produção.

## Objetivos

- **Trabalhar no editor, não apesar dele.** A extensão soma ao que o VS já faz; não
  substitui. Onde o host já entrega (cor de HTML, dobra de elementos HTML), ela não
  entra — assim o comportamento segue o tema do usuário e não trava em mudança de
  versão do IDE.
- **Uma análise, várias vistas.** O lexer roda uma vez por buffer e alimenta cor,
  dobra, pares, estrutura e IntelliSense. Não há um scanner por feature.
- **A lógica independente do IDE mora fora do IDE.** Lexer, parser, classificador,
  pares, dobra e resolução de include vivem em `AspClassic.Core`, que **não referencia
  o VS SDK**. É por isso que eles são testáveis com `dotnet test`, sem abrir o Visual
  Studio, e é lá que estão as 205 provas.
- **Errar por omissão, nunca por excesso.** Arquivo malformado não pode gerar exceção
  nem região absurda; na dúvida, a extensão se cala.
- **Medir antes de decidir.** Toda decisão de escopo carrega o número que a sustentou
  (composição do corpus, custo em ms, prioridade no format map), e fica registrada
  onde é aplicada: nos comentários do código ou na mensagem do commit que a tomou.

### O que fica de fora, e por quê

- **Cor de HTML/JS e dobra de HTML** — o editor do VS já faz os dois. Implementar
  significaria *substituir* a cor do host, pagando o merge de tipo do format map
  classe por classe, para trocar cores que seguem o tema por cores fixas. O colapso de
  JS por chaves **fica**: é o que o host não faz.
- **Servidor LSP** — o IntelliSense é C# nativo MEF sobre o `Core`. Descarta Node,
  handshake de processo e um servidor para manter; o único ativo real das extensões de
  referência era o *dado*, que entrou como tabela C# embutida.
- **Debug, refatoração e validação de erros** — fora de escopo. Em particular não há
  squiggle de include não resolvido: no código real medido, 185 de 193 diretivas
  apontam para arquivos que não existem em disco, e marcar todas pintaria a tela de
  vermelho por um dado que só o servidor do IIS tem.

## O que ele faz

| Recurso | Como | Onde |
|---|---|---|
| Coloração TextMate | gramática + `language-configuration` | `AspClassic.Vsix/Grammars/` |
| Coloração semântica nativa | classifier de projeção + formatos de cor ancorados no tipo legado | `AspClassic.Vsix/Coloring/`, `AspClassic.Core/Coloring/` |
| Dobramento de blocos | `If`/`Sub`/`Function`/`Class`/`Property`/`For`/`Do`/`While`/`Select Case`/`With`, atravessando `<% %>`; JS por chaves. `Ctrl+M, Ctrl+O` (nativo) ou `Ctrl+Shift+M` (comando da extensão) colapsa os métodos (`Sub`/`Function`/`Property`) do arquivo | `AspClassic.Vsix/Outlining/`, `AspClassic.Core/Outlining/`, `AspClassic.Core/Structure/` |
| Par destacado | bloco VBScript mais interno sob o cursor + `<% %>` e `"` | `AspClassic.Vsix/PairHighlight/`, `AspClassic.Core/PairFinding/` |
| Guias de estrutura | linhas verticais de bloco no editor | `AspClassic.Vsix/Structure/` |
| IntelliSense | completion, QuickInfo (hover), signature help | `AspClassic.Vsix/IntelliSense/` |
| Ctrl+Click / Ir para definição | símbolos do arquivo e de includes; no caminho de um `<!--#include file="...">`, abre o arquivo incluído | `AspClassic.Vsix/IntelliSense/AspCtrlClickMouseProcessor.cs`, `Commands/GoToDefinition.vsct`, `IntelliSense/AspNavigation.cs` |
| Includes `<!--#include file="...">` | resolução recursiva (teto 8, guarda de ciclo, só `file=`), consumida por definição, hover e clique no caminho | `AspClassic.Core/Declarations/IncludeResolver.cs` |
| Aviso de include não resolvido | o hover sobre a diretiva diz se resolveu e, se não, **por quê** (não encontrado, enraizado, acima de 1 MB, ilegível, caminho inválido); quando resolve, ensina o `Ctrl+Click` para abrir | `AspClassic.Vsix/IntelliSense/AspQuickInfoSource.cs` |

O caminho de `include` é **relativo ao diretório do arquivo que inclui** — o que o IIS
faz com `file=`. Caminho enraizado não é resolvido.

## Como o código está organizado

```
AspClassic.slnx
├─ AspClassic.Core           netstandard2.0, SEM referência ao VS SDK
│   ├─ Lexing/               AspLexer, Token, LineState, LexerMode, VbKeywords
│   ├─ Model/                AspParser, ParseResult
│   ├─ Structure/            BlockStack, StructureBuilder, HtmlRegionScanner, JsRegionScanner
│   ├─ Outlining/            OutlineSpanBuilder
│   ├─ PairFinding/          PairFinder
│   ├─ Coloring/             AspTokenClassifier, AspTokenCategory
│   ├─ Declarations/         IncludeResolver, FileDeclarations
│   └─ Definitions/          AspDefinitions + definitions.json (recurso embutido)
├─ AspClassic.Vsix           net48 — a casca MEF/WPF que o VS carrega
│   ├─ Coloring/  Outlining/  PairHighlight/  Structure/  IntelliSense/
│   ├─ Package/              AspClassicPackage
│   └─ Support/              AspBufferLocator, BufferParseCache
├─ AspClassic.Core.Tests     net10.0 — 205 testes, sem VS
├─ AspClassic.Vsix.Tests     net48  — 103 testes, com dublês do SDK
└─ tools/DefinitionsConverter
```

A fronteira é a regra: se não precisa do VS para funcionar, não entra no `AspClassic.Vsix`.
O `Core` é `netstandard2.0` justamente para ser consumido pelo `net48` da extensão e
pelo `net10.0` dos testes ao mesmo tempo.

**`definitions.json` é gerado.** A fonte de verdade é
`AspClassic.Core/Definitions/src/`; editar o json à mão quebra `DefinitionsSyncTests`,
que roda o conversor de verdade e compara linha a linha. Ver
[`AspClassic.Core/Definitions/README.md`](AspClassic.Core/Definitions/README.md).

O corpus de teste é um conjunto pequeno de arquivos `.asp` escritos à mão para este
projeto — o que cada um cobre está em
[`AspClassic.Core.Tests/Corpus/LEIA-ME.md`](AspClassic.Core.Tests/Corpus/LEIA-ME.md).

## Build, teste e deploy

```powershell
# Testes
dotnet test AspClassic.Core.Tests      # net10.0
dotnet test AspClassic.Vsix.Tests      # net48

# Build da solução (compila tudo; 'dotnet build' NÃO gera o container VSIX)
dotnet build AspClassic.slnx

# Deploy na instância Experimental do VS 2026 (fecha a instância antes)
./deploy-exp.ps1 -Configuration Debug
```

`deploy-exp.ps1` usa o **MSBuild do Visual Studio** (não o `dotnet`), porque as tasks
do VSSDK só existem no MSBuild completo: `-p:DeployExtension=true`,
`-p:DeployTargetInstanceId=...`, `-p:VSSDKTargetPlatformRegRootSuffix=Exp`. Depois do
deploy ele toca `extensions.configurationchanged` e limpa o `ComponentModelCache` —
sem isso o VS 2026 não recarrega a lista de extensões nem recompõe as partes MEF.

Para gerar o container sem deployar:

```bash
"/c/Program Files/Microsoft Visual Studio/18/Community/MSBuild/Current/Bin/amd64/MSBuild.exe" \
  AspClassic.Vsix/AspClassic.Vsix.csproj -nologo -v:m -p:Configuration=Release -t:Rebuild
# saída: AspClassic.Vsix/bin/Release/net48/AspClassic.Vsix.vsix
```

O `.vsix` é um zip e carrega carimbo de tempo: **o hash muda a cada rebuild**. O
`VSIXInstaller` também recusa instalar enquanto houver um worker do MSBuild vivo
segurando os arquivos — confira `Get-Process MSBuild` antes.

## Terceiros

Gramática TextMate, keywords e mapas de cor derivam de projetos da comunidade (MIT);
os textos de licença estão em `AspClassic.Vsix/Licenses/` e os créditos em
`AspClassic.Vsix/NOTICE`, ambos incluídos no container.

## Licença

MIT — o texto está em [`LICENSE`](LICENSE), na raiz. O mesmo arquivo entra no container
como `License.txt` (é o que o instalador exibe), sem cópia: o csproj liga o arquivo da
raiz. O ícone do Extension Manager é `AspClassic.Vsix/Resources/Icon.png` (90x90).
