# AspClassicSyntaxHighlight

Extensão do Visual Studio para **ASP clássico** (VBScript + HTML). Colore, estrutura
e completa código em arquivos `.asp` — que o VS 2026 não reconhece nativamente.

Alvo: VS 2022+ (17.0 até 19.0), `amd64`. Decisões de arquitetura e o plano das
camadas: [`plano-extensao-asp-classico.md`](plano-extensao-asp-classico.md) — o §12
dele é a lista do que segue aberto. Instalação numa máquina limpa:
[`roteiro-marco-9-maquina-limpa.md`](roteiro-marco-9-maquina-limpa.md).

## O que ele faz

| Recurso | Onde olhar |
|---|---|
| Coloração TextMate (gramática + configuração de linguagem) | `AspClassic.Vsix/Grammars/` |
| Coloração semântica nativa (classifier + formatos de cor) | `AspClassic.Vsix/Coloring/` |
| Dobramento de blocos (`If`/`Sub`/`Class`/`#Region`…) | `AspClassic.Vsix/Outlining/` |
| Par destacado (`If`/`End If`, `Sub`/`End Sub`, `"`/`"`) | `AspClassic.Vsix/PairHighlight/` |
| IntelliSense: completion, QuickInfo, signature help | `AspClassic.Vsix/IntelliSense/` |
| Ctrl+Click / Ir para definição | `AspClassic.Vsix/IntelliSense/AspCtrlClickMouseProcessor.cs`, `Commands/GoToDefinition.vsct` |
| Includes `<!--#include file="...">` (declarações, hover, Ir para definição) | `AspClassic.Core/Declarations/IncludeResolver.cs` |
| Estrutura (guias de bloco) | `AspClassic.Vsix/Structure/` |

A lógica que não depende do IDE mora em `AspClassic.Core` (lexer, parser, definições,
classificador, cálculo de par, spans de dobra): é lá que estão os testes net10.0.
`AspClassic.Vsix` é a casca MEF/WPF que o VS carrega.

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

## Armadilhas já pagas (não desfazer sem ler)

- **`Microsoft.VsSDK.targets` tem de ser importado DEPOIS do `Sdk.targets`** (imports
  explícitos no topo do `AspClassic.Vsix.csproj`). Na ordem inversa o Microsoft.Common
  reseta `PrepareForRunDependsOn` e o pipeline do VSSDK (`GeneratePkgDef`,
  `CreateVsixContainer`, `DeployVsixExtensionFiles`) simplesmente não roda.
- **`ProductArchitecture=amd64` é obrigatório** no `source.extension.vsixmanifest`:
  sem ele o VS 2022+ trata a extensão como legada (VsixV2) e nunca carrega.
- **O content type real de um `.asp` é `WebForms`.** É por ele que os providers MEF
  filtram (`[ContentType("WebForms")]`; o classifier da projeção usa
  `WebFormsProjection`), e é ele que o `AspBufferLocator` usa para achar o buffer
  certo quando o arquivo está num compare/diff.
- **`IncludeDebugSymbolsInVSIXContainer=false` não cobre símbolos de ProjectReference.**
  O `.pdb` do `AspClassic.Core` entra no container por `ReferenceCopyLocalPaths`. O
  `SuppressFromVsix` não resolve (ele casa pelo nome do assembly *sem* extensão e
  leva o `AspClassic.Core.dll` junto); o que resolve é o alvo
  `RemoverSimbolosDeReferenciaDoVsix` no csproj, que tira o item já montado. Pinado
  em `AspClassic.Vsix.Tests/VsixPackagingTests.cs`.
- **`definitions.json` é GERADO** a partir de `AspClassic.Core/Definitions/src/`:
  `DefinitionsSyncTests` roda o conversor de verdade e compara linha a linha. Editar
  o json à mão quebra o teste; a fonte é o `src/`. Ver
  [`AspClassic.Core/Definitions/README.md`](AspClassic.Core/Definitions/README.md).
- **`<License>` e `<Icon>` no manifesto: a ordem e o `TargetPath`.** Os filhos de
  `<Metadata>` são uma `xs:sequence` (`PackageManifestSchema.Metadata.xsd`): `License`
  vem antes de `Icon`, e os dois antes de `Tags` — fora disso o build Release para em
  `VSSDK1062`. E o nome do arquivo **dentro do container** não sai do `%(Link)`: o
  VSSDK usa `GetDirectoryName(Link)` só para o diretório, então sem
  `%(TargetPath)` a entrada vira `LICENSE` e o build para em `VSSDK1310` (licença
  ausente de `License.txt`). Pinado em
  `AspClassic.Vsix.Tests/VsixPackagingTests.cs`.

## Terceiros

Gramática TextMate, keywords e mapas de cor derivam de projetos da comunidade (MIT);
os textos de licença estão em `AspClassic.Vsix/Licenses/` e os créditos em
`AspClassic.Vsix/NOTICE`, ambos incluídos no container.

## Licença

MIT — o texto está em [`LICENSE`](LICENSE), na raiz. O mesmo arquivo entra no container
como `License.txt` (é o que o instalador exibe), sem cópia: o csproj liga o arquivo da
raiz. O ícone do Extension Manager é `AspClassic.Vsix/Resources/Icon.png` (90x90).
