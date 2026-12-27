# AspClassicSyntaxHighlight

**English** · [Português](README.pt-BR.md)

**[Install from the Visual Studio Marketplace](https://marketplace.visualstudio.com/items?itemName=diegomontania.ASPClassicSyntaxHighlight)**

<p align="center"><img src="AspClassic.Vsix/Resources/Icon-128.png" width="128" height="128" alt="Icon: four lines of code, one per color of the extension's palette, on a dark blue background"></p>

A Visual Studio extension for **classic ASP** (VBScript + HTML). It gives `.asp` files
the treatment VS 2026 reserves for first-class languages — color, structure and
IntelliSense — without asking anyone to migrate the code first.

| | |
|---|---|
| Target | VS 2022+ (`[17.0, 19.0)`), `amd64` |
| Version | [Latest on the Marketplace](https://marketplace.visualstudio.com/items?itemName=diegomontania.ASPClassicSyntaxHighlight) |
| License | MIT |

| Without the extension | With the extension |
|---|---|
| <img src="docs/without-extension.gif" width="480" alt="VS 2026 on a .asp file with the legacy WebForms colorizer: &lt;% %&gt; in green, everything else in plain text"> | <img src="docs/with-extension.gif" width="480" alt="The same .asp file with the extension loaded: keywords, strings, comments and numbers colored"> |

Both recordings are the **same file, unedited**, in VS 2026: on the left only what the
IDE ships, on the right with the extension loaded.

## The problem

VS 2026 does not recognize `.asp` as a language. The file opens, but it comes up
practically dead: no block folding, no pair highlighting, no completion, no
go-to-definition. Anyone maintaining classic ASP works in an editor that does not
understand what it is reading.

What VS offers these files today is the legacy WebForms colorizer, which paints
`<% %>` and nothing else. The real pain sits in the two thirds that are VBScript:
measured across 30 real files, `VBScript inside <% %>` is **66.9% of lines**, against
10.4% HTML, 20.9% client-side JS and 1.8% CSS.

Rewriting the legacy is not on the table. This extension exists to make the editor
usable over code that is already in production.

## Goals

- **Work with the editor, not against it.** The extension adds to what VS already does
  rather than replacing it. Where the host already delivers — HTML color, folding of
  HTML elements — the extension stays out, so behavior follows the user's theme and
  does not break when the IDE version changes.
- **One analysis, several views.** The lexer runs once per buffer and feeds color,
  folding, pairs, structure and IntelliSense. There is no scanner per feature.
- **Logic that does not need the IDE lives outside the IDE.** Lexer, parser,
  classifier, pairs, folding and include resolution live in `AspClassic.Core`, which
  **does not reference the VS SDK**. That is why they are testable with `dotnet test`,
  without opening Visual Studio, and that is where the 205 tests live.
- **Fail by omission, never by excess.** A malformed file must not produce an
  exception or an absurd region; when in doubt, the extension stays quiet.
- **Measure before deciding.** Every scope decision carries the number that supported
  it — corpus composition, cost in ms, priority in the format map — and it is recorded
  where it is applied: in the code's comments or in the commit message that made it.

### What is deliberately out, and why

- **HTML/JS color and HTML folding** — the VS editor already does both. Implementing
  them would mean *replacing* the host's color, paying the format map's type merge
  class by class, to swap theme-aware colors for fixed ones. **JS folding by braces
  stays**: that is what the host does not do.
- **An LSP server** — IntelliSense is native C# MEF over the `Core`. That drops Node,
  the process handshake and a server to maintain; the only real asset in the reference
  extensions was the *data*, which came in as an embedded C# table.
- **Debugging, refactoring and error validation** — out of scope. In particular there
  is no squiggle for unresolved includes: in the real code measured, 185 of 193
  directives point at files that do not exist on disk, and marking them all would
  paint the screen red over data only the IIS server has.

## What it does

| Feature | How | Where |
|---|---|---|
| TextMate coloring | grammar + `language-configuration` | `AspClassic.Vsix/Grammars/` |
| Native semantic coloring | projection classifier + color formats anchored to the legacy type | `AspClassic.Vsix/Coloring/`, `AspClassic.Core/Coloring/` |
| Block folding | `If`/`Sub`/`Function`/`Class`/`Property`/`For`/`Do`/`While`/`Select Case`/`With`, crossing `<% %>`; JS by braces. `Ctrl+M, Ctrl+O` (native) or `Ctrl+Shift+M` (extension command) collapses the file's methods (`Sub`/`Function`/`Property`) | `AspClassic.Vsix/Outlining/`, `AspClassic.Core/Outlining/`, `AspClassic.Core/Structure/` |
| Pair highlighting | innermost VBScript block under the cursor + `<% %>` and `"` | `AspClassic.Vsix/PairHighlight/`, `AspClassic.Core/PairFinding/` |
| Structure guides | vertical block lines in the editor | `AspClassic.Vsix/Structure/` |
| IntelliSense | completion, QuickInfo (hover), signature help | `AspClassic.Vsix/IntelliSense/` |
| Ctrl+Click / Go To Definition | symbols in the file and in includes; on an `<!--#include file="...">` path, opens the included file | `AspClassic.Vsix/IntelliSense/AspCtrlClickMouseProcessor.cs`, `Commands/GoToDefinition.vsct`, `IntelliSense/AspNavigation.cs` |
| `<!--#include file="...">` | recursive resolution (depth cap 8, cycle guard, `file=` only), consumed by definition, hover and path click | `AspClassic.Core/Declarations/IncludeResolver.cs` |
| Unresolved-include notice | hovering the directive says whether it resolved and, if not, **why** (not found, rooted, over 1 MB, unreadable, invalid path); when it resolves, it teaches `Ctrl+Click` to open it | `AspClassic.Vsix/IntelliSense/AspQuickInfoSource.cs` |

The `include` path is **relative to the directory of the file doing the including** —
what IIS does with `file=`. Rooted paths are not resolved.

## How the code is organized

```
AspClassic.slnx
├─ AspClassic.Core           netstandard2.0, NO reference to the VS SDK
│   ├─ Lexing/               AspLexer, Token, LineState, LexerMode, VbKeywords
│   ├─ Model/                AspParser, ParseResult
│   ├─ Structure/            BlockStack, StructureBuilder, HtmlRegionScanner, JsRegionScanner
│   ├─ Outlining/            OutlineSpanBuilder
│   ├─ PairFinding/          PairFinder
│   ├─ Coloring/             AspTokenClassifier, AspTokenCategory
│   ├─ Declarations/         IncludeResolver, FileDeclarations
│   └─ Definitions/          AspDefinitions + definitions.json (embedded resource)
├─ AspClassic.Vsix           net48 — the MEF/WPF shell VS loads
│   ├─ Coloring/  Outlining/  PairHighlight/  Structure/  IntelliSense/
│   ├─ Package/              AspClassicPackage
│   └─ Support/              AspBufferLocator, BufferParseCache
├─ AspClassic.Core.Tests     net10.0 — 205 tests, no VS
├─ AspClassic.Vsix.Tests     net48  — 103 tests, with SDK doubles
└─ tools/DefinitionsConverter
```

The boundary is the rule: if it does not need VS to work, it does not go into
`AspClassic.Vsix`. `Core` targets `netstandard2.0` precisely so it can be consumed by
the extension's `net48` and the tests' `net10.0` at the same time.

**`definitions.json` is generated.** The source of truth is
`AspClassic.Core/Definitions/src/`; editing the json by hand breaks
`DefinitionsSyncTests`, which runs the real converter and compares line by line. See
[`AspClassic.Core/Definitions/README.md`](AspClassic.Core/Definitions/README.md).

The test corpus is a small set of `.asp` files written by hand for this project — what
each one covers is in
[`AspClassic.Core.Tests/Corpus/LEIA-ME.md`](AspClassic.Core.Tests/Corpus/LEIA-ME.md)
*(in Portuguese)*.

## Build, test and deploy

```powershell
# Tests
dotnet test AspClassic.Core.Tests      # net10.0
dotnet test AspClassic.Vsix.Tests      # net48

# Solution build (compiles everything; 'dotnet build' does NOT produce the VSIX container)
dotnet build AspClassic.slnx

# Deploy to the VS 2026 Experimental instance (close the instance first)
./deploy-exp.ps1 -Configuration Debug
```

`deploy-exp.ps1` uses the **Visual Studio MSBuild** (not `dotnet`), because the VSSDK
tasks only exist in the full MSBuild: `-p:DeployExtension=true`,
`-p:DeployTargetInstanceId=...`, `-p:VSSDKTargetPlatformRegRootSuffix=Exp`. After
deploying it touches `extensions.configurationchanged` and clears the
`ComponentModelCache` — without that, VS 2026 does not reload the extension list or
recompose the MEF parts.

To produce the container without deploying:

```bash
"/c/Program Files/Microsoft Visual Studio/18/Community/MSBuild/Current/Bin/amd64/MSBuild.exe" \
  AspClassic.Vsix/AspClassic.Vsix.csproj -nologo -v:m -p:Configuration=Release -t:Rebuild
# output: AspClassic.Vsix/bin/Release/net48/AspClassic.Vsix.vsix
```

A `.vsix` is a zip and carries a timestamp: **the hash changes on every rebuild**.
`VSIXInstaller` also refuses to install while an MSBuild worker is alive holding the
files — check `Get-Process MSBuild` first.

## Third party

The TextMate grammar, keywords and color maps derive from community projects (MIT);
the license texts are in `AspClassic.Vsix/Licenses/` and the credits in
`AspClassic.Vsix/NOTICE`, both included in the container.

## License

MIT — the text is in [`LICENSE`](LICENSE), at the root. The same file goes into the
container as `License.txt` (that is what the installer displays), with no copy: the
csproj links the root file. The Extension Manager icon is
`AspClassic.Vsix/Resources/Icon.png` (90x90).
