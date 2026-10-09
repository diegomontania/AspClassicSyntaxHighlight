using System.Linq;
using AspClassic.Core.Model;
using AspClassic.Core.Structure;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class HtmlRegionScannerTests
    {
        private static Region[] Html(string src)
        {
            return AspParser.Parse(src).HtmlRegions.ToArray();
        }

        [Fact]
        public void ParSimples_GeraRegiao()
        {
            var src = "<div class=\"x\">\ntexto\n</div>";
            var regions = Html(src);
            Assert.Single(regions);
            Assert.Equal(0, regions[0].Start);
            Assert.Equal(src.Length, regions[0].End);
        }

        [Fact]
        public void Aninhado_GeraDuasRegioes()
        {
            var src = "<div>\n<span>a</span>\n</div>";
            var regions = Html(src);
            Assert.Equal(2, regions.Length);
        }

        [Fact]
        public void CaseInsensitive()
        {
            var src = "<DIV>\nx\n</div>";
            Assert.Single(Html(src));
        }

        [Fact]
        public void VoidElements_SelfClosing_Ignorados()
        {
            var src = "<br>\n<img src=\"a\">\n<hr/>\nx";
            Assert.Empty(Html(src));
        }

        [Fact]
        public void FechamentoSemAbertura_Ignorado()
        {
            var src = "</div>\nx";
            Assert.Empty(Html(src));
        }

        [Fact]
        public void R3_AtravessaAsp_NaoColapsa()
        {
            // Tag aberta antes de um <% e fechada depois: fora (R3).
            var src = "<div>\n<% If a Then %>\nx\n<% End If %>\n</div>";
            Assert.Empty(Html(src));
        }

        [Fact]
        public void R3_TagForaDoAsp_Colapsa()
        {
            var src = "<% x = 1 %>\n<div>\ntexto\n</div>";
            Assert.Single(Html(src));
        }

        [Fact]
        public void AberturaSemFechamento_NaoGeraRegiao()
        {
            var src = "<div>\ntexto";
            Assert.Empty(Html(src));
        }
    }
}
