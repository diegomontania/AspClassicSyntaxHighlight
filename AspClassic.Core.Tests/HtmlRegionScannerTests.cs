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

        // As linhas eram contadas varrendo '\n' desde o início do arquivo e
        // agora saem de um índice de linhas: o número tem de ser o mesmo, em
        // especial na primeira linha e com CRLF.
        [Fact]
        public void Linhas_SaemDoIndiceDeLinhas()
        {
            var src = "<div>\r\n<p>x</p>\r\n</div>";
            var regions = Html(src);
            Assert.Equal(2, regions.Length);
            var p = regions[0]; // fecha primeiro, na linha 2
            Assert.Equal(2, p.StartLine);
            Assert.Equal(2, p.EndLine);
            var div = regions[1];
            Assert.Equal(1, div.StartLine);
            Assert.Equal(3, div.EndLine);
        }

        [Fact]
        public void Linhas_PrimeiraLinhaSemQuebra()
        {
            var src = "<div></div>";
            var region = Assert.Single(Html(src));
            Assert.Equal(1, region.StartLine);
            Assert.Equal(1, region.EndLine);
        }

        // Guarda de COMPLEXIDADE, não de velocidade: o contador de '\n' desde o
        // início por tag custava ~2,1 s neste mesmo arquivo (medido) — 200× o
        // orçamento, e o parse roda a cada keystroke.
        [Fact]
        public void ArquivoGrande_NaoVoltaAoQuadratico()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 4000; i++) sb.Append("<div>\r\n<p>x</p>\r\n</div>\r\n");
            var src = sb.ToString(); // 8000 tags
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Html(src);
            sw.Stop();
            Assert.True(sw.ElapsedMilliseconds < 1000,
                $"{sw.ElapsedMilliseconds} ms em 8000 tags (quadrático era ~2100 ms, linear ~9 ms)");
        }
    }
}
