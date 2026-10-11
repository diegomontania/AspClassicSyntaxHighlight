using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AspClassic.Core.Lexing;

namespace AspClassic.Core.Structure
{
    // Colapso de HTML (Marco 8): pares de tags viram regiões. Regra R3: o par
    // só colapsa se NENHUM <% (AspOpen) ficar entre a abertura e o fechamento
    // — tags abertas em ramos VBScript diferentes ficam de fora (errar por
    // omissão). JS fica fora (R7 mínimo). Void elements e self-closing são
    // ignorados.
    public static class HtmlRegionScanner
    {
        private static readonly Regex TagRe = new Regex(
            @"</?(?<name>[a-zA-Z][a-zA-Z0-9]*)\b[^>]*?(?<self>/)?>",
            RegexOptions.Compiled);

        private static readonly HashSet<string> VoidElements = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            "area", "base", "br", "col", "embed", "hr", "img", "input",
            "link", "meta", "param", "source", "track", "wbr",
        };

        public static IReadOnlyList<Region> Scan(string text, IReadOnlyList<Token> tokens)
        {
            var result = new List<Region>();
            if (string.IsNullOrEmpty(text)) return result;

            var aspOpens = new SortedSet<int>(
                tokens.Where(t => t.Kind == TokenKind.AspOpen).Select(t => t.Start));

            // Linhas indexadas uma vez: antes, cada tag varria o texto desde o
            // início para contar '\n' — 8000 tags custavam 2,1 s por varredura.
            var lineStarts = LineIndex.Starts(text);
            // Buffer reaproveitado: a pilha era copiada com ToArray().ToList() a
            // cada tag de fechamento (array + List por tag, no caminho quente).
            var matches = new List<(string name, int openStart, int openEnd, int openLine)>();

            var stack = new Stack<(string name, int openStart, int openEnd, int openLine)>();
            for (var m = TagRe.Match(text); m.Success; m = m.NextMatch())
            {
                var line = LineIndex.Of(lineStarts, m.Index) + 1;

                var name = m.Groups["name"].Value;
                var isClosing = m.Value[1] == '/';
                var isSelfClosing = m.Groups["self"].Success || m.Value.EndsWith("/>");
                if (isSelfClosing || VoidElements.Contains(name)) continue;
                // comentários <!--- --> e declarações <!DOCTYPE vêm com name
                // vazio ou com '!' no início — o regex não os pega (exige
                // letra no começo). Seguro.

                if (!isClosing)
                {
                    stack.Push((name, m.Index, m.Index + m.Length, line));
                }
                else
                {
                    // procura o par correspondente na pilha (topo primeiro)
                    matches.Clear();
                    matches.AddRange(stack);
                    int idx = matches.FindIndex(e => e.name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (idx < 0) continue; // fechamento sem abertura: ignora
                    var open = matches[idx];
                    // desempilha até o par (descarta aberturas intermediárias
                    // sem fechamento — R8)
                    while (stack.Count > 0 && stack.Peek() != open) stack.Pop();
                    if (stack.Count == 0) continue;
                    stack.Pop();

                    // R3: sem <% entre a abertura e o fechamento
                    if (aspOpens.GetViewBetween(open.openStart, m.Index).Count > 0) continue;

                    result.Add(new Region(
                        BlockKind.Html, open.openStart, m.Index + m.Length,
                        open.openLine, line, open.openEnd, m.Index));
                }
            }
            return result;
        }
    }
}
