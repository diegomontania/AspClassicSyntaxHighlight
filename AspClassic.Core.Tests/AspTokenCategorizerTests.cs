using AspClassic.Core.Coloring;
using AspClassic.Core.Lexing;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class AspTokenCategorizerTests
    {
        private static Token T(TokenKind kind, string text)
            => new Token(kind, 0, text?.Length ?? 0, 1, text);

        [Fact]
        public void Keyword_EhVbKeyword()
        {
            Assert.Equal(AspTokenCategory.VbKeyword, AspTokenCategorizer.Map(T(TokenKind.Keyword, "function")));
            Assert.Equal(AspTokenCategory.VbKeyword, AspTokenCategorizer.Map(T(TokenKind.Keyword, "end")));
        }

        [Fact]
        public void IdentificadorAspObject_EhAspObject()
        {
            Assert.Equal(AspTokenCategory.AspObject, AspTokenCategorizer.Map(T(TokenKind.Identifier, "Request")));
            Assert.Equal(AspTokenCategory.AspObject, AspTokenCategorizer.Map(T(TokenKind.Identifier, "response")));
            Assert.Equal(AspTokenCategory.AspObject, AspTokenCategorizer.Map(T(TokenKind.Identifier, "ERR")));
        }

        [Fact]
        public void IdentificadorFuncaoVb_EhVbFunction()
        {
            Assert.Equal(AspTokenCategory.VbFunction, AspTokenCategorizer.Map(T(TokenKind.Identifier, "CStr")));
            Assert.Equal(AspTokenCategory.VbFunction, AspTokenCategorizer.Map(T(TokenKind.Identifier, "ubound")));
        }

        [Fact]
        public void IdentificadorComum_EhNone()
        {
            Assert.Equal(AspTokenCategory.None, AspTokenCategorizer.Map(T(TokenKind.Identifier, "sResultado")));
        }

        [Fact]
        public void StringComentarioNumero_Delimitador_CategoriasProprias()
        {
            // O classifier próprio cobre tudo no trecho ASP; HTML delega.
            Assert.Equal(AspTokenCategory.VbString, AspTokenCategorizer.Map(T(TokenKind.String, "\"x\"")));
            Assert.Equal(AspTokenCategory.VbComment, AspTokenCategorizer.Map(T(TokenKind.Comment, "' x")));
            Assert.Equal(AspTokenCategory.VbNumber, AspTokenCategorizer.Map(T(TokenKind.Number, "42")));
            Assert.Equal(AspTokenCategory.AspDelimiter, AspTokenCategorizer.Map(T(TokenKind.AspOpen, "<%")));
            Assert.Equal(AspTokenCategory.AspDelimiter, AspTokenCategorizer.Map(T(TokenKind.AspClose, "%>")));
        }

        [Fact]
        public void TokenNulo_EhNone()
        {
            Assert.Equal(AspTokenCategory.None, AspTokenCategorizer.Map(null));
        }
    }
}
