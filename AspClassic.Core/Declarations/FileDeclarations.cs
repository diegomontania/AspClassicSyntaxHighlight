using System;
using System.Collections.Generic;
using System.Linq;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;

namespace AspClassic.Core.Declarations
{
    // Nomes declarados no arquivo (Marco 6/6b): funções/subs locais para a
    // completion e go-to-definition. Varre os tokens: keyword Function/Sub
    // seguida de Identifier.
    public static class FileDeclarations
    {
        public static IReadOnlyList<string> Collect(ParseResult parse)
        {
            return CollectWithPositions(parse).Select(d => d.Name).ToList();
        }

        public static IReadOnlyList<Declaration> CollectWithPositions(ParseResult parse)
        {
            var result = new List<Declaration>();
            if (parse == null) return result;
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
                    result.Add(new Declaration(next.Text, next.Start));
            }
            return result;
        }
    }

    public struct Declaration
    {
        public Declaration(string name, int position)
        {
            Name = name;
            Position = position;
        }

        public string Name { get; }
        public int Position { get; }
    }
}
