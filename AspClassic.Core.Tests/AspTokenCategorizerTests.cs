using AspClassic.Core.Coloring;
using AspClassic.Core.Lexing;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class AspTokenCategorizerTests
    {
        private static Token T(TokenKind kind, string text)
            => new Token(kind, 0, text?.Length ?? 0, 1, text);

        private static AspTokenCategory Map(TokenKind kind, string text)
            => AspTokenCategorizer.Map(T(kind, text));

        [Fact]
        public void KeywordDeControle_EhControlFlow()
        {
            foreach (var word in new[] { "if", "then", "else", "elseif", "end", "for", "next", "do", "loop", "while", "wend", "select", "case", "with", "exit" })
                Assert.Equal(AspTokenCategory.ControlFlow, Map(TokenKind.Keyword, word));
        }

        [Fact]
        public void KeywordDeDeclaracao_EhVbKeyword()
        {
            foreach (var word in new[] { "dim", "function", "sub", "class", "const", "redim", "call", "set", "option", "on" })
                Assert.Equal(AspTokenCategory.VbKeyword, Map(TokenKind.Keyword, word));
            // lexer não tokeniza dim/redim como keyword — vale como Identifier
            Assert.Equal(AspTokenCategory.VbKeyword, Map(TokenKind.Identifier, "Dim"));
            Assert.Equal(AspTokenCategory.VbKeyword, Map(TokenKind.Identifier, "ReDim"));
        }

        [Fact]
        public void Modificador_EhModifier()
        {
            Assert.Equal(AspTokenCategory.Modifier, Map(TokenKind.Keyword, "private"));
            Assert.Equal(AspTokenCategory.Modifier, Map(TokenKind.Keyword, "public"));
            Assert.Equal(AspTokenCategory.Modifier, Map(TokenKind.Keyword, "byref"));
            // lexer não tokeniza byval como keyword — vale como Identifier
            Assert.Equal(AspTokenCategory.Modifier, Map(TokenKind.Identifier, "ByVal"));
        }

        [Fact]
        public void ConstantesDeLinguagem_EhConstantLanguage()
        {
            foreach (var word in new[] { "empty", "false", "nothing", "null", "true" })
                Assert.Equal(AspTokenCategory.ConstantLanguage, Map(TokenKind.Identifier, word));
        }

        [Fact]
        public void OperadorPalavra_EhVbKeyword()
        {
            // Pedido do usuário: operadores-palavra em azul.
            foreach (var word in new[] { "mod", "and", "not", "or", "xor", "is", "eqv", "imp", "like", "typeof" })
                Assert.Equal(AspTokenCategory.VbKeyword, Map(TokenKind.Identifier, word));
        }

        [Fact]
        public void PalavrasReservadasAzuis_EhVbKeyword()
        {
            foreach (var word in new[]
            {
                "As", "Boolean", "Byte", "Currency", "Debug", "Double", "Enum",
                "Event", "Implements", "Integer", "Long", "LSet", "RaiseEvent",
                "RSet", "Shared", "Single", "Type", "Variant",
            })
                Assert.Equal(AspTokenCategory.VbKeyword, Map(TokenKind.Identifier, word));
        }

        [Fact]
        public void ObjetoIntrinseco_EhAspObject()
        {
            Assert.Equal(AspTokenCategory.AspObject, Map(TokenKind.Identifier, "Request"));
            Assert.Equal(AspTokenCategory.AspObject, Map(TokenKind.Identifier, "response"));
            Assert.True(AspTokenCategorizer.IsAspObject("SERVER"));
        }

        [Fact]
        public void ColecaoIntrinseca_EhIntrinsicCollection()
        {
            Assert.Equal(AspTokenCategory.IntrinsicCollection, Map(TokenKind.Identifier, "Form"));
            Assert.Equal(AspTokenCategory.IntrinsicCollection, Map(TokenKind.Identifier, "QueryString"));
        }

        [Fact]
        public void MembroIntrinseco_ContextFreeColore()
        {
            // Membros colorem soltos (listas); a regra do ponto corrige.
            Assert.Equal(AspTokenCategory.IntrinsicActionMember, Map(TokenKind.Identifier, "Write"));
            Assert.Equal(AspTokenCategory.IntrinsicMember, Map(TokenKind.Identifier, "MapPath"));
        }

        [Fact]
        public void FuncaoInterna_EhBuiltinFunction()
        {
            Assert.Equal(AspTokenCategory.BuiltinFunction, Map(TokenKind.Identifier, "CStr"));
            Assert.Equal(AspTokenCategory.BuiltinFunction, Map(TokenKind.Identifier, "ubound"));
            // artefatos de Dictionary removidos (§9.8)
            Assert.Equal(AspTokenCategory.None, Map(TokenKind.Identifier, "Add"));
            Assert.Equal(AspTokenCategory.None, Map(TokenKind.Identifier, "Item"));
        }

        [Fact]
        public void ConstanteVb_EhBuiltinConstant()
        {
            Assert.Equal(AspTokenCategory.BuiltinConstant, Map(TokenKind.Identifier, "vbCrLf"));
            Assert.Equal(AspTokenCategory.BuiltinConstant, Map(TokenKind.Identifier, "vbTextCompare")); // correção §9.1
            Assert.Equal(AspTokenCategory.BuiltinConstant, Map(TokenKind.Identifier, "vbSunday"));
        }

        [Fact]
        public void Evento_EhEventHandler()
        {
            Assert.Equal(AspTokenCategory.EventHandler, Map(TokenKind.Identifier, "Session_OnStart"));
            Assert.Equal(AspTokenCategory.EventHandler, Map(TokenKind.Identifier, "Class_Initialize"));
        }

        [Fact]
        public void StringComentarioNumero_Delimitador_CategoriasProprias()
        {
            Assert.Equal(AspTokenCategory.VbString, Map(TokenKind.String, "\"x\""));
            Assert.Equal(AspTokenCategory.VbComment, Map(TokenKind.Comment, "' x"));
            Assert.Equal(AspTokenCategory.VbNumber, Map(TokenKind.Number, "42"));
            Assert.Equal(AspTokenCategory.AspDelimiter, Map(TokenKind.AspOpen, "<%"));
            Assert.Equal(AspTokenCategory.AspDelimiter, Map(TokenKind.AspClose, "%>"));
        }

        [Fact]
        public void IdentificadorComum_EhNone()
        {
            Assert.Equal(AspTokenCategory.None, Map(TokenKind.Identifier, "sResultado"));
        }

        [Fact]
        public void TokenNulo_EhNone()
        {
            Assert.Equal(AspTokenCategory.None, AspTokenCategorizer.Map(null));
        }
    }
}
