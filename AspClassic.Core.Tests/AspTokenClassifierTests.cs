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
        public void IdentificadorSemParenteses_EhVariable()
        {
            var src = "<% x = sResultado %>";
            Assert.Equal(AspTokenCategory.Variable, CatOf(src, "sResultado"));
        }

        [Fact]
        public void MembroAposPonto_ColoreConformeTabelaPorObjeto()
        {
            var src = "<% a = Response.Buffer : b = Request.Buffer : c = Response.Write %>";
            Assert.Equal(AspTokenCategory.IntrinsicMember, CatOf(src, "Response.Buffer".Substring(9)));
            // "Request.Buffer" não existe na tabela do Request -> variável cinza
            var parse = AspParser.Parse(src);
            var tokens = AspTokenClassifier.Classify(parse, src);
            var reqBuffer = src.IndexOf("Buffer", src.IndexOf("Request.Buffer") + 8, System.StringComparison.Ordinal);
            Assert.Equal(AspTokenCategory.Variable, tokens.First(t => t.Start == reqBuffer).Category);
            Assert.Equal(AspTokenCategory.IntrinsicActionMember, CatOf(src, "Response.Write".Substring(9)));
        }

        [Fact]
        public void AcoesAzuis_LockUnlockWrite_AposPonto()
        {
            var src = "<% Application.Lock\nApplication.Unlock %>";
            Assert.Equal(AspTokenCategory.IntrinsicActionMember, CatOf(src, "Application.Lock".Substring(12)));
            Assert.Equal(AspTokenCategory.IntrinsicActionMember, CatOf(src, "Application.Unlock".Substring(12)));
        }

        [Fact]
        public void ColecaoAposPonto_EhIntrinsicCollection()
        {
            var src = "<% x = Request.Form(\"a\") : y = Session.Contents(\"b\") %>";
            Assert.Equal(AspTokenCategory.IntrinsicCollection, CatOf(src, "Request.Form".Substring(8)));
            Assert.Equal(AspTokenCategory.IntrinsicCollection, CatOf(src, "Session.Contents".Substring(8)));
        }

        [Fact]
        public void MembroSolto_ContextFreeColore()
        {
            // Listas estilo "Request: BinaryRead TotalBytes" colorem soltos.
            var src = "<% x = Buffer %>";
            Assert.Equal(AspTokenCategory.IntrinsicMember, CatOf(src, "Buffer"));
        }

        [Fact]
        public void MembroDeOutroObjeto_AposPonto_ViraVariavel()
        {
            // Buffer é do Response; Request.Buffer vira variável cinza.
            var src = "<% x = Request.Buffer %>";
            var parse = AspParser.Parse(src);
            var tokens = AspTokenClassifier.Classify(parse, src);
            var bufferStart = src.IndexOf("Buffer", System.StringComparison.Ordinal);
            Assert.Equal(AspTokenCategory.Variable, tokens.First(t => t.Start == bufferStart).Category);
        }
    }
}
