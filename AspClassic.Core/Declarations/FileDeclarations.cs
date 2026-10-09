using System;
using System.Collections.Generic;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;

namespace AspClassic.Core.Declarations
{
    // Nomes declarados no arquivo (Marco 6): funções/subs locais para a
    // completion. Varre os tokens: keyword Function/Sub seguida de Identifier.
    public static class FileDeclarations
    {
        public static IReadOnlyList<string> Collect(ParseResult parse)
        {
            var names = new List<string>();
            if (parse == null) return names;
            var tokens = parse.Tokens;
            for (int i = 0; i + 1 < tokens.Count; i++)
            {
                var t = tokens[i];
                if (t.Kind != TokenKind.Keyword) continue;
                if (!t.Text.Equals("function", StringComparison.OrdinalIgnoreCase)
                    && !t.Text.Equals("sub", StringComparison.OrdinalIgnoreCase))
                    continue;
                var next = tokens[i + 1];
                if (next.Kind == TokenKind.Identifier)
                    names.Add(next.Text);
            }
            return names;
        }
    }
}
