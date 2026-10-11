using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AspClassic.Core.Lexing;

namespace AspClassic.Core.Structure
{
    // Colapso de JS por chaves (Marco 8, R7 mínimo): varre os blocos
    // <script>...</script> (sem runat=server — o VBScript de servidor já é
    // coberto pelo StructureBuilder). Chaves dentro de strings são puladas;
    // R3: par com <% no meio não colapsa.
    public static class JsRegionScanner
    {
        private static readonly Regex ScriptOpenRe = new Regex(
            @"<script\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ScriptCloseRe = new Regex(
            @"</script\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RunatServerRe = new Regex(
            @"runat\s*=\s*[""']?\s*server", RegexOptions.IgnoreCase);

        public static IReadOnlyList<Region> Scan(string text, IReadOnlyList<Token> tokens)
        {
            var result = new List<Region>();
            if (string.IsNullOrEmpty(text)) return result;

            var aspOpens = new SortedSet<int>(
                tokens.Where(t => t.Kind == TokenKind.AspOpen).Select(t => t.Start));

            // Linhas indexadas uma vez por varredura: antes, cada par de chaves
            // contava '\n' desde o início do arquivo duas vezes — O(chaves ×
            // tamanho), medido em 2,8 s para 8000 chaves, a cada keystroke.
            var lineStarts = LineIndex.Starts(text);

            for (var open = ScriptOpenRe.Match(text); open.Success; open = open.NextMatch())
            {
                if (RunatServerRe.IsMatch(open.Value)) continue; // servidor: fora (VBScript cobre)
                var close = ScriptCloseRe.Match(text, open.Index + open.Length);
                if (!close.Success) continue;
                var bodyStart = open.Index + open.Length;
                var bodyEnd = close.Index;
                ScanBraces(text, bodyStart, bodyEnd, aspOpens, lineStarts, result);
            }
            return result;
        }

        private static void ScanBraces(string text, int from, int to, SortedSet<int> aspOpens, int[] lineStarts, List<Region> result)
        {
            var stack = new Stack<int>();
            bool inString = false;
            char stringChar = '\0';

            for (int i = from; i < to; i++)
            {
                var c = text[i];
                if (inString)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == stringChar) inString = false;
                    continue;
                }
                if (c == '"' || c == '\'') { inString = true; stringChar = c; continue; }
                if (c == '/' && i + 1 < to && text[i + 1] == '/')
                {
                    while (i < to && text[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < to && text[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < to && !(text[i] == '*' && text[i + 1] == '/')) i++;
                    i++;
                    continue;
                }
                if (c == '{') { stack.Push(i); continue; }
                if (c == '}')
                {
                    if (stack.Count == 0) continue;
                    var openPos = stack.Pop();
                    // R3: sem <% entre as chaves
                    if (aspOpens.GetViewBetween(openPos, i).Count > 0) continue;
                    result.Add(new Region(
                        BlockKind.Js, openPos, i + 1,
                        LineIndex.Of(lineStarts, openPos) + 1, LineIndex.Of(lineStarts, i) + 1,
                        openPos + 1, i));
                }
            }
        }
    }
}
