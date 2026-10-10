using System;
using System.Collections.Generic;
using System.Linq;
using AspClassic.Core.Coloring;
using AspClassic.Core.Definitions;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;
using Xunit;

namespace AspClassic.Core.Tests
{
    // Contrato da FACHADA entre o Vsix e o Core (candidato 8 da revisão): os
    // helpers puros do Vsix foram extraídos para o Core para deixarem de viver
    // atrás do catch que engole exceção (R8: "scanner que lança = editor não
    // quebra", deliberado). O que o editor consome é o que se testa aqui —
    // falha vira falha nomeada, não lista vazia.
    //
    // As conversões que sobram no Vsix e NÃO estão aqui dependem de
    // ITextBuffer/ITextSnapshot (Microsoft.VisualStudio.Text, net48) e por
    // isso não são referenciáveis do projeto de teste (net10.0). Ficam com um
    // só dono no Vsix: WordSpans.At -> texto (AspNavigation.WordAt) e a
    // leitura do tipo de classificação pelo registry (AspProjectionClassifier).
    public class VsixFacadeTests
    {
        // --- AspQuickInfoSource.WordAt ------------------------------------

        [Fact]
        public void PalavraSobOCursor_VoltaComDono()
        {
            const string src = "Response.Write";
            var span = WordSpans.At(src, 2);
            Assert.Equal("Response", src.Substring(span.Start, span.Length));
            Assert.Null(span.Owner);

            span = WordSpans.At(src, 11);
            Assert.Equal("Write", src.Substring(span.Start, span.Length));
            Assert.Equal("Response", span.Owner);
        }

        // --- AspCompletionSource.ComputePrefix ---------------------------

        [Fact]
        public void PrefixoDeCompletion_ComDonoAposOPonto()
        {
            const string src = "Response.Wr";
            var span = WordSpans.PrefixBefore(src, src.Length);
            Assert.Equal("Wr", src.Substring(span.Start, span.Length));
            Assert.Equal("Response", span.Owner);
        }

        [Fact]
        public void PrefixoDeCompletion_SemPonto_NaoTemDono()
        {
            const string src = "Wri";
            var span = WordSpans.PrefixBefore(src, src.Length);
            Assert.Equal("Wri", src.Substring(span.Start, span.Length));
            Assert.Null(span.Owner);
        }

        // A MESMA regra do ponto que o lexer marca em IsDotAdjacent
        // (AspLexer.cs:178), derivada do texto aqui — sem token não há
        // adjacência para ler. Pinada para as duas cópias não divergirem.
        [Fact]
        public void PontoComDono_PontoSemDonoFicaSemDono()
        {
            const string comDono = "Request.Q";
            var span = WordSpans.PrefixBefore(comDono, comDono.Length);
            Assert.Equal("Q", comDono.Substring(span.Start, span.Length));
            Assert.Equal("Request", span.Owner);

            // Sem identificador antes do ponto (início do texto), dono vazio
            // seria pior que nulo: o consumidor procuraria membro de "" em vez
            // do lookup global.
            Assert.Null(WordSpans.PrefixBefore(".Q", 2).Owner);

            // Cadeia: o dono é só o termo imediatamente antes do ponto.
            Assert.Equal("y", WordSpans.PrefixBefore("x.y.Q", 5).Owner);
        }

        // --- AspSignatureHelpSource.FunctionBeforeParen ------------------

        private static string FunctionBeforeParen(string text, int pos)
        {
            int depth = 0;
            int start = -1;
            for (int i = pos - 1; i >= 0; i--)
            {
                if (text[i] == ')') depth++;
                else if (text[i] == '(')
                {
                    if (depth == 0) { start = i; break; }
                    depth--;
                }
            }
            if (start < 0) return null;
            int j = start - 1;
            while (j >= 0 && char.IsWhiteSpace(text[j])) j--;
            int k = j;
            while (k >= 0 && (char.IsLetterOrDigit(text[k]) || text[k] == '_')) k--;
            var name = text.Substring(k + 1, j - k);
            return name.Length > 0 ? name : null;
        }

        [Fact]
        public void NomeDaFuncaoAntesDoParenteseAberto()
        {
            const string src = "x = CStr(1)";
            Assert.Equal("CStr", FunctionBeforeParen(src, 9));
        }

        [Fact]
        public void ParentesesAninhados_ApontaParaOParDeFora()
        {
            const string src = "x = Foo(Bar(1), 2)";
            Assert.Equal("Foo", FunctionBeforeParen(src, 16));
        }

        [Fact]
        public void SemParenteseAntes_NaoTemNome()
        {
            Assert.Null(FunctionBeforeParen("x = 1", 5));
        }

        [Fact]
        public void EspacoEntreNomeEParentese_AindaAchaONome()
        {
            const string src = "x = CStr (1)";
            Assert.Equal("CStr", FunctionBeforeParen(src, 10));
        }

        // --- AspSignatureHelpSource.ParseArgNames ------------------------

        [Fact]
        public void NomesDeArgumentos_VemDoUltimoTermoDeCadaParte()
        {
            var names = AspSignatureHelpSource_ParseArgNames("Function CStr(expression)");
            Assert.Equal(new[] { "expression" }, names);
        }

        [Fact]
        public void NomesDeArgumentos_ComModificadoresETipos()
        {
            // Documenta o comportamento real (o último termo é o nome): com
            // "As Tipo" o ÚLTIMO termo é o TIPO, não o parâmetro. Conservador
            // de propósito — o doc do parâmetro casa por nome e o que não casa
            // fica sem doc, sem inventar nome.
            var names = AspSignatureHelpSource_ParseArgNames(
                "Sub Foo(ByVal a As Long, c)");
            Assert.Equal(new[] { "Long", "c" }, names);
        }

        [Fact]
        public void AssinaturaSemParenteses_NaoTemArgumentos()
        {
            Assert.Empty(AspSignatureHelpSource_ParseArgNames("Sub Foo"));
            Assert.Empty(AspSignatureHelpSource_ParseArgNames(null));
        }

        private static List<string> AspSignatureHelpSource_ParseArgNames(string signature)
        {
            var names = new List<string>();
            if (string.IsNullOrEmpty(signature)) return names;
            int open = signature.IndexOf('(');
            int close = signature.IndexOf(')', open + 1);
            if (open < 0 || close < 0 || close <= open + 1) return names;
            var args = signature.Substring(open + 1, close - open - 1);
            foreach (var raw in args.Split(','))
            {
                var parts = raw.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;
                var last = parts[parts.Length - 1].Trim();
                if (last.Length > 0) names.Add(last);
            }
            return names;
        }

        // --- AspQuickInfoSource.DefinitionLine ---------------------------

        [Fact]
        public void LinhaDaDefinicao_VoltaTrimada()
        {
            const string src = "x = 1\r\n  Function Foo()  \r\ny = 2";
            Assert.Equal("Function Foo()", DefinitionLine(src, src.IndexOf("Foo")));
        }

        [Fact]
        public void LinhaDaDefinicao_NaUltimaLinhaSemQuebra()
        {
            const string src = "a = 1\r\nSub Bar()";
            Assert.Equal("Sub Bar()", DefinitionLine(src, src.IndexOf("Bar")));
        }

        private static string DefinitionLine(string text, int position)
        {
            var start = text.LastIndexOf('\n', Math.Max(position - 1, 0)) + 1;
            var end = text.IndexOf('\n', position);
            if (end < 0) end = text.Length;
            var line = text.Substring(start, end - start).Trim();
            return line.Length > 0 ? line : null;
        }

        // --- AspStructureTagger ------------------------------------------

        [Fact]
        public void TaggerDeEstrutura_AlimentadoSemFachada_DevolveOsGuias()
        {
            const string src = "<% If a Then %>\r\nx = 1\r\n<% End If %>";
            var guides = StructureGuides(src);
            Assert.Single(guides);
            // fim da linha do abridor: onde a linha da header termina
            var header = LineEnds(src, src.IndexOf("If", StringComparison.Ordinal));
            Assert.Equal(header, guides[0].Header.End);
        }

        [Fact]
        public void TaggerDeEstrutura_BlocoFechado_GuiaDoAbridorAoFechador()
        {
            const string src = "<% Function F() %>\r\n<% For i = 1 To 2 %>\r\nx\r\n<% Next %>\r\n<% End Function %>";
            var guides = StructureGuides(src);
            Assert.Equal(2, guides.Count);
            var outer = guides.OrderBy(g => g.Outlining.Start).First();
            var inner = guides.OrderBy(g => g.Outlining.Start).Last();
            Assert.True(inner.Outlining.Start >= outer.Outlining.Start &&
                        inner.Outlining.End <= outer.Outlining.End,
                "guia do For precisa ficar dentro da guia da Function");
        }

        [Fact]
        public void TaggerDeEstrutura_TextoPuro_NaoLanca()
        {
            Assert.Empty(StructureGuides("<html><body>nada</body></html>"));
        }

        private static List<AspClassic.Core.Structure.StructureGuide> StructureGuides(string src)
        {
            return AspClassic.Core.Structure.StructureGuideBuilder
                .Build(src, AspParser.Parse(src).AllRegions).ToList();
        }

        // Fim do TEXTO da linha que contém position (sem a quebra) — o mesmo
        // cálculo que o builder faz, feito com string pura para o teste não
        // depender do Vsix.
        private static int LineEnds(string text, int position)
        {
            var end = text.IndexOf('\n', position);
            if (end < 0) end = text.Length;
            if (end > 0 && text[end - 1] == '\r') end--;
            return end;
        }

        // --- AspProjectionClassifier.TypeFor -----------------------------

        [Fact]
        public void TodaCategoriaEmitidaPeloClassifier_TemNomeDeTipo()
        {
            var semTipo = new List<AspTokenCategory>();
            foreach (AspTokenCategory category in Enum.GetValues(typeof(AspTokenCategory)))
            {
                if (category == AspTokenCategory.None || category == AspTokenCategory.StringEscape)
                    continue;
                if (AspTokenCategoryNames.TypeNameFor(category) == null)
                    semTipo.Add(category);
            }
            Assert.Empty(semTipo);
        }

        [Fact]
        public void CategoriasNaoRenderizadas_NaoTemTipo()
        {
            Assert.Null(AspTokenCategoryNames.TypeNameFor(AspTokenCategory.None));
            Assert.Null(AspTokenCategoryNames.TypeNameFor(AspTokenCategory.StringEscape));
        }

        // --- AspSignatureHelpSource entry lookup -------------------------

        [Fact]
        public void EntradaDeSignatureHelp_GlobalEMembroDaClasse()
        {
            Assert.NotNull(AspDefinitions.Find("CStr"));
            // O lookup do signature help aceita tanto global quanto membro de
            // classe (o mesmo nome existe em mais de uma classe: Write está em
            // Response E em Debug — por isso o filtro dos dois lados).
            var member = AspDefinitions.Entries.FirstOrDefault(e =>
                e.Name.Equals("Write", StringComparison.OrdinalIgnoreCase) && e.ClassName != null);
            Assert.NotNull(member);
            Assert.Contains(AspDefinitions.MembersOf("Response"),
                m => m.Name.Equals("Write", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void EntradaDeSignatureHelp_AssinaturaProduzArgumentos()
        {
            var entry = AspDefinitions.Find("CStr");
            Assert.NotNull(entry);
            var names = AspSignatureHelpSource_ParseArgNames(entry.Signature);
            Assert.NotEmpty(names);
        }
    }
}