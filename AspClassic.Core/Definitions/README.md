# Definitions

Fonte de verdade do IntelliSense (Marco 6) e dos membros dos intrínsecos ASP.

## Peças

- `src/*.asp` — definições em formato VBScript com doc comments (`''' <summary>` /
  `''' <param name="x">`). `__functions.asp` e `__objects.asp` vêm de
  `zbecknell/asp-classic-support` (MIT — atribuição no NOTICE); `asp-intrinsics.asp`
  é autorado neste repo.
- `src/keywords.json` e `src/operators.json` — vocabulário com documentação.
- `src/member-categories.json` — categoria de **cor** de membro de objeto
  intrínseco, por nome: `"collection"` (`Request.Form`, `Session.Contents`…) ou
  `"action"` (`Response.Write`, `Application.Lock`/`Unlock`). É fato **autorado**,
  não derivável da assinatura: `Contents(key)` e `Cookies(key)` são coleções por
  convenção do ASP, e `Lock()` não se distingue de `Abandon()` pela assinatura.
  Quem consome é o `AspTokenClassifier` (via `AspDefinitions.MemberCategories`) —
  marcar um membro aqui já o colore, sem editar o classifier.
- `definitions.json` — **gerado**. Embutido como recurso no `AspClassic.Core`
  (`AspDefinitions`).
- `tools/DefinitionsConverter` — o conversor (na solution desde o candidato 9).

## Regenerar

    dotnet run --project tools/DefinitionsConverter -- AspClassic.Core/Definitions/src AspClassic.Core/Definitions/definitions.json

O comando roda da raiz do repo. Não editar `definitions.json` à mão: `AspClassic.Core.Tests`
tem `DefinitionsSyncTests`, que roda o conversor sobre `src/` e falha se o json versionado
divergir — o drift vira falha de teste, não descoberta meses depois.
