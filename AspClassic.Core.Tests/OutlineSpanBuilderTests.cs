using System.Linq;
using AspClassic.Core.Model;
using AspClassic.Core.Outlining;
using AspClassic.Core.Structure;
using Xunit;

namespace AspClassic.Core.Tests
{
    // Contrato da conversão Region -> OutlineSpan (a camada sem testes que o
    // grafo apontou: entre ParseResult.Regions e o IOutliningRegionTag).
    public class OutlineSpanBuilderTests
    {
        private static OutlineSpan[] Build(string src)
        {
            return OutlineSpanBuilder.Build(src, AspParser.Parse(src).Regions).ToArray();
        }

        [Fact]
        public void RegiaoUnica_SpanCobreLinhasInteiras()
        {
            var src = "<% If a Then %>\r\n<div>\r\n<% End If %>\r\n</div>";
            var spans = Build(src);
            Assert.Single(spans);
            var s = spans[0];
            Assert.Equal(0, s.Start);
            // span termina no fim da linha do End If, incluindo a quebra
            var endIfLineEnd = src.IndexOf("</div>", System.StringComparison.Ordinal);
            Assert.Equal(endIfLineEnd, s.End);
            // collapsed termina antes da quebra da linha do End If
            Assert.Equal(endIfLineEnd - 2, s.CollapsedEnd);
            Assert.Equal("<% If a Then %> ...", s.Hint);
        }

        [Fact]
        public void RegioesAninhadas_PaiContemFilho()
        {
            // Caso do bug real: Function com For dentro. O filho precisa ficar
            // estritamente dentro do pai, e o collapsed do filho dentro do
            // collapsed do pai — sem sobreposição parcial.
            var src = "<% Function F() %>\r\n<% For i = 1 To 2 %>\r\nx\r\n<% Next %>\r\n<% End Function %>\r\nnext";
            var spans = Build(src);
            Assert.Equal(2, spans.Length);

            var parent = spans.Single(s => s.Start == 0);
            var child = spans.Single(s => s.Start != 0);

            Assert.True(parent.Start <= child.Start);
            Assert.True(child.End <= parent.End);
            Assert.True(parent.CollapsedStart <= child.CollapsedStart);
            Assert.True(child.CollapsedEnd <= parent.CollapsedEnd);

            // collapsed do pai termina antes da quebra da linha do End Function
            var nextLine = src.IndexOf("next", System.StringComparison.Ordinal);
            Assert.Equal(nextLine, parent.End);
            Assert.Equal(parent.End - 2, parent.CollapsedEnd);
            Assert.Equal("<% Function F() %> ...", parent.Hint);
        }

        [Fact]
        public void UltimaLinhaSemQuebraFinal_ColapsadoIgualSpan()
        {
            var src = "<% If a Then %>\r\nb\r\n<% End If %>";
            var spans = Build(src);
            Assert.Single(spans);
            Assert.Equal(src.Length, spans[0].End);
            // sem quebra final, nada a excluir do collapsed
            Assert.Equal(spans[0].End, spans[0].CollapsedEnd);
        }

        [Fact]
        public void FimDeLinhaLF_Apenas_ExcluiUmCaractere()
        {
            var src = "<% If a Then %>\n<div>\n<% End If %>\n</div>";
            var spans = Build(src);
            Assert.Single(spans);
            Assert.Equal(spans[0].End - 1, spans[0].CollapsedEnd);
        }

        [Fact]
        public void BlocoDeUmaLinha_GeraSpanDeUmaLinha()
        {
            var src = "<% Sub S() : End Sub %>\r\nx";
            var spans = Build(src);
            Assert.Single(spans);
            var s = spans[0];
            Assert.Equal(0, s.Start);
            Assert.Equal(src.IndexOf("x", System.StringComparison.Ordinal), s.End);
            Assert.Equal(s.End - 2, s.CollapsedEnd);
        }

        [Fact]
        public void Hint_CapadoEm100Caracteres()
        {
            var first = new string('a', 150);
            var src = "<% If " + first + " Then %>\r\nb\r\n<% End If %>";
            var spans = Build(src);
            Assert.Single(spans);
            Assert.Equal(100 + 4, spans[0].Hint.Length); // 100 + " ..."
        }

        [Fact]
        public void TextoVazio_SemSpans()
        {
            Assert.Empty(OutlineSpanBuilder.Build("", AspParser.Parse("").Regions));
        }

        [Fact]
        public void RegiaoNaPrimeiraLinha_ClampNaoEstoura()
        {
            // Region.End pode cair no fim do arquivo sem quebra; clamp a
            // text.Length - 1 não pode estourar nem gerar span degenerado.
            var src = "<% If a Then %>";
            var spans = Build(src);
            // If sem fechador não gera região (R8) — span vazio, sem exceção
            Assert.Empty(spans);
        }

        // regions era guardado e text não: a guarda avaliava text.Length sobre
        // null. Mesma simetria que StructureGuideBuilder.Build já tinha.
        [Fact]
        public void TextNulo_DevolveVazio()
        {
            Assert.Empty(OutlineSpanBuilder.Build(null, AspParser.Parse("<% If a Then %>").Regions));
        }

        [Fact]
        public void RegionsNulas_DevolveVazio()
        {
            Assert.Empty(OutlineSpanBuilder.Build("<% If a Then %>", null));
        }

        // O tipo do bloco viaja para o OutlineSpan: é ele que o tagger lê para
        // marcar métodos como IsImplementation e habilitar o Collapse to
        // Definitions nativo do editor.
        [Theory]
        [InlineData("<% Sub S() %>\r\nx\r\n<% End Sub %>", BlockKind.Sub)]
        [InlineData("<% Function F() %>\r\nx\r\n<% End Function %>", BlockKind.Function)]
        [InlineData("<% Property Get P() %>\r\nx\r\n<% End Property %>", BlockKind.Property)]
        [InlineData("<% If a Then %>\r\nx\r\n<% End If %>", BlockKind.If)]
        [InlineData("<% For i = 1 To 2 %>\r\nx\r\n<% Next %>", BlockKind.For)]
        public void Kind_VemDaRegiao(string src, BlockKind esperado)
        {
            var span = Assert.Single(Build(src));
            Assert.Equal(esperado, span.Kind);
        }
    }
}
