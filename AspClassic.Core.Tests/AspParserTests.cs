using System;
using AspClassic.Core.Model;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class AspParserTests
    {
        // C4, pela costura do tokenizador: o lexer nunca estoura por conteúdo,
        // então o `catch` do Parse (R8) só é alcançável se algo DENTRO do parse
        // estourar. O que se pina: bug interno vira ParseResult VAZIO — o
        // arquivo perde o realce, o editor não quebra — e não sobe exceção; o
        // rastro vai para o Trace (não observável daqui, por desenho).
        [Fact]
        public void Parse_TokenizadorQueEstoura_DevolveVazioSemLancar()
        {
            var resultado = AspParser.Parse("<% If x Then %>",
                _ => throw new InvalidOperationException("bug interno"));

            Assert.Empty(resultado.Tokens);
            Assert.Empty(resultado.LineStates);
            Assert.Empty(resultado.Regions);
            Assert.Empty(resultado.HtmlRegions);
            Assert.Empty(resultado.JsRegions);
        }

        [Fact]
        public void Parse_SemCostura_UsaOLexerDeVerdade()
        {
            var resultado = AspParser.Parse("<% If x Then %>");

            Assert.Contains(resultado.Tokens, t => t.Kind == AspClassic.Core.Lexing.TokenKind.Keyword);
        }
    }
}
