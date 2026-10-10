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

        // --- Classificação sem contexto (o vocabulário do módulo) ---

        [Fact]
        public void TokenNulo_NaoQuebra()
        {
            Assert.Empty(AspTokenClassifier.Classify(null, ""));
        }

        [Fact]
        public void IdentificadorComum_EhVariable()
        {
            Assert.Equal(AspTokenCategory.Variable, CatOf("<% sResultado %>", "sResultado"));
        }

        [Fact]
        public void ObjetoIntrinseco_EhAspObject()
        {
            Assert.Equal(AspTokenCategory.AspObject, CatOf("<% Request %>", "Request"));
            Assert.Equal(AspTokenCategory.AspObject, CatOf("<% response %>", "response"));
        }

        [Fact]
        public void ColecaoIntrinseca_EhIntrinsicCollection()
        {
            Assert.Equal(AspTokenCategory.IntrinsicCollection, CatOf("<% Form %>", "Form"));
            Assert.Equal(AspTokenCategory.IntrinsicCollection, CatOf("<% QueryString %>", "QueryString"));
        }

        [Fact]
        public void MembroSolto_ContextFreeColore()
        {
            // Listas estilo "Request: BinaryRead TotalBytes" colorem soltos.
            Assert.Equal(AspTokenCategory.IntrinsicMember, CatOf("<% x = Buffer %>", "Buffer"));
            Assert.Equal(AspTokenCategory.IntrinsicActionMember, CatOf("<% x = Write %>", "Write"));
        }

        [Fact]
        public void FuncaoInterna_EhBuiltinFunction()
        {
            Assert.Equal(AspTokenCategory.BuiltinFunction, CatOf("<% CStr(x) %>", "CStr"));
            Assert.Equal(AspTokenCategory.BuiltinFunction, CatOf("<% ubound(a) %>", "ubound"));
        }

        [Fact]
        public void ConstanteVb_EhBuiltinConstant()
        {
            Assert.Equal(AspTokenCategory.BuiltinConstant, CatOf("<% x = vbCrLf %>", "vbCrLf"));
            Assert.Equal(AspTokenCategory.BuiltinConstant, CatOf("<% x = vbTextCompare %>", "vbTextCompare")); // correção §9.1
            Assert.Equal(AspTokenCategory.BuiltinConstant, CatOf("<% x = vbSunday %>", "vbSunday"));
        }

        [Fact]
        public void Evento_EhEventHandler()
        {
            Assert.Equal(AspTokenCategory.EventHandler, CatOf("<% Session_OnStart %>", "Session_OnStart"));
            Assert.Equal(AspTokenCategory.EventHandler, CatOf("<% Class_Initialize %>", "Class_Initialize"));
        }

        [Fact]
        public void ConstantesDeLinguagem_EhConstantLanguage()
        {
            foreach (var word in new[] { "Empty", "False", "Nothing", "Null", "True" })
                Assert.Equal(AspTokenCategory.ConstantLanguage, CatOf($"<% x = {word} %>", word));
        }

        [Fact]
        public void StringComentarioNumero_Delimitador_CategoriasProprias()
        {
            Assert.Equal(AspTokenCategory.VbString, CatOf("<% s = \"abc\" %>", "\"abc\""));
            Assert.Equal(AspTokenCategory.VbComment, CatOf("<% ' x %>", "' x"));
            Assert.Equal(AspTokenCategory.VbNumber, CatOf("<% x = 42 %>", "42"));
            Assert.Equal(AspTokenCategory.AspDelimiter, CatOf("<% x %>", "<%"));
        }

        // --- Contexto: ponto, parêntese, definição ---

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
