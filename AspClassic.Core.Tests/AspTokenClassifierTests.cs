using System.Linq;
using AspClassic.Core.Coloring;
using AspClassic.Core.Model;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class AspTokenClassifierTests
    {
        private static AspTokenCategory CatOf(string src, string word)
        {
            var parse = AspParser.Parse(src);
            var tokens = AspTokenClassifier.Classify(parse, src);
            var wordStart = src.IndexOf(word, System.StringComparison.Ordinal);
            return tokens.First(t => t.Start == wordStart).Category;
        }

        [Fact]
        public void ChamadaDeFuncaoDoUsuario_EhFunctionName()
        {
            var src = "<% x = FormatarValor(v) %>";
            Assert.Equal(AspTokenCategory.FunctionName, CatOf(src, "FormatarValor"));
        }

        [Fact]
        public void NomeNaDefinicao_EhFunctionName()
        {
            var src = "<% Function FormatarValor(v)\nEnd Function %>";
            Assert.Equal(AspTokenCategory.FunctionName, CatOf(src, "FormatarValor"));
        }

        [Fact]
        public void ChamadaDeIntrinseco_MantemCategoriaPropria()
        {
            var src = "<% x = CStr(v)\nRequest.Form(\"a\") %>";
            Assert.Equal(AspTokenCategory.BuiltinFunction, CatOf(src, "CStr"));
            Assert.Equal(AspTokenCategory.AspObject, CatOf(src, "Request"));
        }

        [Fact]
        public void IdentificadorSemParenteses_EhNone()
        {
            var src = "<% x = sResultado %>";
            Assert.Equal(AspTokenCategory.None, CatOf(src, "sResultado"));
        }
    }
}
