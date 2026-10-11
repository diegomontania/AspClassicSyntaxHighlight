using AspClassic.Core.Model;
using AspClassic.Core.PairFinding;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class PairFinderTests
    {
        private static (PairSpan a, PairSpan b) Find(string src, int caret)
        {
            return PairFinder.Find(src, AspParser.Parse(src), caret);
        }

        private static string At(string src, PairSpan span) => src.Substring(span.Start, span.Length);

        [Fact]
        public void CaretNaLinhaDoAbridor_DestacaPar()
        {
            var src = "<% Private Function F()\nEnd Function %>";
            // "Function" começa na posição 11; caret em qualquer lugar da linha
            var (a, b) = Find(src, 3);
            Assert.Equal("Function", At(src, a));
            Assert.Equal("End Function", At(src, b));
        }

        [Fact]
        public void CaretNaLinhaDoFechador_DestacaPar()
        {
            var src = "<% Private Function F()\nEnd Function %>";
            var (a, b) = Find(src, src.IndexOf("End Function") + 2);
            Assert.Equal("End Function", At(src, a));
            Assert.Equal("Function", At(src, b));
        }

        [Fact]
        public void Aninhado_CaretNaLinhaDoFilho_PrefereBlocoInterno()
        {
            var src = "<% Function F()\nFor i = 1 To 2\nx = i\nNext\nEnd Function %>";
            // caret na linha do For → par For/Next (não Function/End Function)
            var (a, b) = Find(src, src.IndexOf("For"));
            Assert.Equal("For", At(src, a));
            Assert.Equal("Next", At(src, b));
        }

        [Fact]
        public void CaretForaDeLinhaDePar_SemPar()
        {
            var src = "<% Function F()\nx = 1\nEnd Function %>";
            var (a, b) = Find(src, src.IndexOf("x = 1"));
            Assert.Equal(0, a.Length);
            Assert.Equal(0, b.Length);
        }

        [Fact]
        public void CaretNoAspOpen_DestacaDelimitadores()
        {
            var src = "<% x = 1 %>";
            var (a, b) = Find(src, 0);
            Assert.Equal("<%", At(src, a));
            Assert.Equal("%>", At(src, b));
        }

        [Fact]
        public void CaretNoAspClose_DestacaDelimitadores()
        {
            var src = "<% x = 1 %>";
            var (a, b) = Find(src, src.IndexOf("%>"));
            Assert.Equal("%>", At(src, a));
            Assert.Equal("<%", At(src, b));
        }

        [Fact]
        public void IfComElse_CaretNoEndIf_DestacaIfEEndIf()
        {
            var src = "<% If a Then\nx = 1\nElse\ny = 2\nEnd If %>";
            var (a, b) = Find(src, src.IndexOf("End If"));
            Assert.Equal("End If", At(src, a));
            Assert.Equal("If", At(src, b));
        }

        [Fact]
        public void CaretEmLinhaVazia_SemPar()
        {
            var src = "<% Function F()\n\nEnd Function %>";
            var (a, b) = Find(src, src.IndexOf("End Function") - 1);
            Assert.Equal(0, a.Length);
            Assert.Equal(0, b.Length);
        }

        // A guarda cobria parse e deixava text passar: caret >= text.Length
        // desreferenciava text.Length sobre null.
        [Fact]
        public void TextNulo_SemParESemExcecao()
        {
            var (a, b) = PairFinder.Find(null, AspParser.Parse("<% If a Then %>"), 0);
            Assert.Equal(0, a.Length);
            Assert.Equal(0, b.Length);
        }

        [Fact]
        public void ParseNulo_SemParESemExcecao()
        {
            var (a, b) = PairFinder.Find("<% If a Then %>", null, 0);
            Assert.Equal(0, a.Length);
            Assert.Equal(0, b.Length);
        }
    }
}
