using System;
using System.Collections.Generic;
using System.Diagnostics;
using AspClassic.Core.Lexing;
using AspClassic.Core.Structure;

namespace AspClassic.Core.Model
{
    /// <summary>Fachada: lexer + pilha de blocos. Nunca lança por conteúdo malformado (R8).</summary>
    public static class AspParser
    {
        public static ParseResult Parse(string text) => Parse(text, t => new AspLexer(t).Tokenize());

        /// <summary>
        /// Costura de teste do C4: o lexer nunca estoura por conteúdo, então o
        /// `catch` de proteção (R8) só é alcançável se algo DENTRO do parse
        /// estourar — injetar o tokenizador é a única entrada que chega lá.
        /// </summary>
        public static ParseResult Parse(string text, Func<string, LexResult> tokenizar)
        {
            try
            {
                var lex = tokenizar(text);
                var regions = StructureBuilder.Build(lex.Tokens);
                // Marco 8: pares de tags HTML (R3-safe) e chaves JS em
                // <script> de cliente, em listas separadas para não mudar o
                // contrato de Regions.
                var htmlRegions = HtmlRegionScanner.Scan(text, lex.Tokens);
                var jsRegions = JsRegionScanner.Scan(text, lex.Tokens);
                return new ParseResult(lex.Tokens, lex.LineStates, regions, htmlRegions, jsRegions);
            }
            catch (Exception ex)
            {
                // R8: entrada malformada não derruba o editor — o arquivo fica
                // sem realce. Mas o catch NU também escondia BUG INTERNO: o
                // sintoma (realce do arquivo inteiro sumindo) não deixava
                // rastro nenhum, nem no Output do VS. O rastro vai para o
                // Trace; a degradação continua a mesma.
                Trace.TraceError("AspParser.Parse falhou; o realce do arquivo fica vazio: " + ex);
                return new ParseResult(new List<Token>(), new List<LineState>(),
                    new List<Region>(), new List<Region>(), new List<Region>());
            }
        }
    }
}
