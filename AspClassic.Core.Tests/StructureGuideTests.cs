using System.Linq;
using AspClassic.Core.Model;
using AspClassic.Core.Structure;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class StructureGuideTests
    {
        private static StructureGuide[] Build(string src)
        {
            return StructureGuideBuilder.Build(src, AspParser.Parse(src).Regions).ToArray();
        }

        [Fact]
        public void BlocoSimples_GuiaDaLinhaDoAbridorAteAFimDoFechador()
        {
            var src = "<% If a Then %>\r\nx = 1\r\n<% End If %>";
            var guides = Build(src);
            Assert.Single(guides);
            var g = guides[0];
            // header: linha 1 completa (sem quebra)
            Assert.Equal(0, g.Header.Start);
            Assert.Equal(src.IndexOf("\r\n"), g.Header.End);
            // guia: do TOPO da linha do abridor ao fim da linha do fechador
            Assert.Equal(0, g.GuideLine.Start);
            Assert.Equal(src.Length, g.GuideLine.End);
            // âncora: posição absoluta do primeiro não-branco da linha 1
            Assert.Equal(0, g.Anchor);
        }

        [Fact]
        public void PrivateFunction_AncoraNoInicioDoStatement()
        {
            var src = "<%\r\n    Private Function F()\r\nx = 1\r\n    End Function\r\n%>";
            var g = Build(src)[0];
            // posição absoluta do "P" (linha 2 começa em 3; +4 de indentação)
            Assert.Equal(8, g.Anchor);
        }

        [Fact]
        public void BlocoDeControle_AncoraNoInicioDoStatement()
        {
            var src = "<%\r\n    If x Then\r\ny = 1\r\n    End If\r\n%>";
            var g = Build(src)[0];
            Assert.Equal(8, g.Anchor); // posição absoluta do "I"
        }

        [Fact]
        public void Aninhado_GuiaDoFilhoDentroDaGuiaDoPai()
        {
            var src = "<% Function F()\r\nFor i = 1 To 2\r\nx = i\r\nNext\r\nEnd Function %>";
            var guides = Build(src);
            Assert.Equal(2, guides.Length);
            var parent = guides.Single(g => g.Header.Length == src.IndexOf("\r\n"));
            var child = guides.Single(g => g.Header.Length != src.IndexOf("\r\n"));
            Assert.True(child.GuideLine.Start >= parent.GuideLine.Start);
            Assert.True(child.GuideLine.End <= parent.GuideLine.End);
        }

        [Fact]
        public void UltimaLinhaSemQuebra_GuiaTerminaNoFimDoTexto()
        {
            var src = "<% If a Then\r\nx = 1\r\nEnd If";
            var g = Build(src)[0];
            Assert.Equal(src.Length, g.GuideLine.End);
        }

        [Fact]
        public void BlocoDeUmaLinha_SemGuia()
        {
            // If ternário/de uma linha não ganha guia.
            var src = "<% If a Then b : c %>";
            Assert.Empty(Build(src));
        }

        [Fact]
        public void TextoVazio_SemGuias()
        {
            Assert.Empty(Build(""));
        }
    }
}
