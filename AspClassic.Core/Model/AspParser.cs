using System.Collections.Generic;
using AspClassic.Core.Lexing;
using AspClassic.Core.Structure;

namespace AspClassic.Core.Model
{
    /// <summary>Fachada: lexer + pilha de blocos. Nunca lança por conteúdo malformado (R8).</summary>
    public static class AspParser
    {
        public static ParseResult Parse(string text)
        {
            try
            {
                var lex = new AspLexer(text).Tokenize();
                var regions = StructureBuilder.Build(lex.Tokens);
                return new ParseResult(lex.Tokens, lex.LineStates, regions);
            }
            catch
            {
                return new ParseResult(new List<Token>(), new List<LineState>(), new List<Region>());
            }
        }
    }
}
