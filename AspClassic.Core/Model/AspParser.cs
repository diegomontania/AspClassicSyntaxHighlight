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
                // Marco 8: pares de tags HTML (R3-safe) e chaves JS em
                // <script> de cliente, em listas separadas para não mudar o
                // contrato de Regions.
                var htmlRegions = HtmlRegionScanner.Scan(text, lex.Tokens);
                var jsRegions = JsRegionScanner.Scan(text, lex.Tokens);
                return new ParseResult(lex.Tokens, lex.LineStates, regions, htmlRegions, jsRegions);
            }
            catch
            {
                return new ParseResult(new List<Token>(), new List<LineState>(),
                    new List<Region>(), new List<Region>(), new List<Region>());
            }
        }
    }
}
