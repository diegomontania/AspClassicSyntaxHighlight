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
    // O que o Vsix mantém sob ITextBuffer/ITextSnapshot (WordAt,
    // DefinitionLine, TypeFor pelo registry) deixou de ser replicado aqui:
    // AspClassic.Vsix.Tests referencia o Vsix direto (net48 +
    // InternalsVisibleTo) e chama os membros internos de verdade. Aqui fica
    // só a parte que é API pública do Core.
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

        // --- AspSignatureHelpSource / AspQuickInfoSource -----------------
        // FunctionBeforeParen, ParseArgNames, DefinitionLine e WordAt vivem
        // como internal no Vsix e são cobertos direto por
        // AspClassic.Vsix.Tests (AspSignatureHelpSourceTests,
        // AspQuickInfoDefinitionLineTests, AspNavigationWordAtTests).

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
                if (category == AspTokenCategory.None)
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
    }
}