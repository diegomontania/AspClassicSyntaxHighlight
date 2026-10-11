using System.Linq;
using AspClassic.Core.Coloring;
using AspClassic.Core.Definitions;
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

        // --- Fonte única: a lista de membros é o definitions.json ---

        [Fact]
        public void MembroDeclaradoNaFonte_ColoreAposPonto()
        {
            // Todo membro que o definitions.json declara para o objeto intrínseco
            // colore após o ponto — sem tabela paralela neste arquivo.
            foreach (var objectName in new[]
                     { "Request", "Response", "Server", "Session", "Application", "ObjectContext" })
            {
                var declared = AspDefinitions.MembersOf(objectName)
                    .Select(e => e.Name)
                    .Distinct(System.StringComparer.OrdinalIgnoreCase)
                    .ToList();
                Assert.NotEmpty(declared);

                foreach (var member in declared)
                {
                    var src = $"<% x = {objectName}.{member} %>";
                    var memberStart = src.IndexOf(member, System.StringComparison.OrdinalIgnoreCase);
                    var classified = AspTokenClassifier.Classify(AspParser.Parse(src), src)
                        .First(t => t.Start == memberStart).Category;
                    Assert.True(classified != AspTokenCategory.Variable,
                        $"{objectName}.{member} está na fonte mas não coloriu");
                }
            }
        }

        [Fact]
        public void MembrosQueSoExistiamNaFonte_Coloram()
        {
            // Server.CreateObject e Response.CodePage/LCID existiam só no
            // definitions.json; agora o classifier lê de lá.
            Assert.Equal(AspTokenCategory.IntrinsicMember, CatOf("<% x = Server.CreateObject(\"a\") %>", "CreateObject"));
            Assert.Equal(AspTokenCategory.IntrinsicMember, CatOf("<% Response.CodePage = 65001 %>", "CodePage"));
            Assert.Equal(AspTokenCategory.IntrinsicMember, CatOf("<% Response.LCID = 1033 %>", "LCID"));
        }

        [Fact]
        public void PalavraDeOutroObjeto_NaoViraMembro()
        {
            // A fonte não declara Buffer para o Server: continua variável.
            var src = "<% x = Server.Buffer %>";
            var memberStart = src.IndexOf("Buffer", System.StringComparison.Ordinal);
            var classified = AspTokenClassifier.Classify(AspParser.Parse(src), src)
                .First(t => t.Start == memberStart).Category;
            Assert.Equal(AspTokenCategory.Variable, classified);
        }

        // A CATEGORIA do membro também vem da fonte: cada membro que o
        // definitions.json marca como coleção/ação recebe a cor da marca, sem
        // lista paralela de nomes neste projeto (era o que existia antes:
        // IntrinsicCollections e ActionMembers mantidos à mão aqui).
        [Fact]
        public void CategoriaDeclaradaNaFonte_EhACorDoMembro()
        {
            Assert.NotEmpty(AspDefinitions.MemberCategories);

            foreach (var par in AspDefinitions.MemberCategories)
            {
                AspTokenCategory esperado;
                if (par.Value == "collection") esperado = AspTokenCategory.IntrinsicCollection;
                else if (par.Value == "action") esperado = AspTokenCategory.IntrinsicActionMember;
                else
                {
                    Assert.Fail($"categoria desconhecida na fonte: '{par.Value}' ({par.Key})");
                    return;
                }

                // O membro tem de existir em ALGUM objeto intrínseco: marca
                // órfã no json não pode passar despercebida.
                var dono = new[] { "Request", "Response", "Server", "Session", "Application" }
                    .FirstOrDefault(o => AspDefinitions.MembersOf(o)
                        .Any(e => string.Equals(e.Name, par.Key, System.StringComparison.OrdinalIgnoreCase)));
                Assert.True(dono != null, $"{par.Key} está marcado na fonte mas nenhum objeto o declara");

                var src = $"<% x = {dono}.{par.Key} %>";
                var membroStart = src.IndexOf(par.Key, System.StringComparison.OrdinalIgnoreCase);
                var categoria = AspTokenClassifier.Classify(AspParser.Parse(src), src)
                    .First(t => t.Start == membroStart).Category;

                Assert.Equal(esperado, categoria);
            }
        }
    }
}
