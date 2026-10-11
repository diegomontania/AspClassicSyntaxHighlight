using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AspClassic.Core.Lexing;

namespace AspClassic.Core.Structure
{
    // Colapso de JS por chaves (Marco 8, R7 mínimo): varre os blocos
    // <script>...</script> que NÃO são VBScript. Quem decide é o `language=`,
    // com a MESMA regra do AspLexer.EnterScriptTag: language="vbscript" é VB;
    // sem language, runat=server é VB (padrão do ASP); qualquer outro language
    // (javascript/jscript) é JS, mesmo com runat=server. O VBScript — de
    // cliente ou de servidor — fica com o StructureBuilder. Chaves dentro de
    // strings são puladas; R3: par com <% no meio não colapsa.
    public static class JsRegionScanner
    {
        private static readonly Regex ScriptOpenRe = new Regex(
            @"<script\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ScriptCloseRe = new Regex(
            @"</script\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RunatServerRe = new Regex(
            @"runat\s*=\s*[""']?\s*server", RegexOptions.IgnoreCase);
        private static readonly Regex LanguageRe = new Regex(
            @"language\s*=\s*[""']?\s*([a-z]+)", RegexOptions.IgnoreCase);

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
                if (EhVbscript(open.Value)) continue; // VB: o StructureBuilder cobre
                var close = ScriptCloseRe.Match(text, open.Index + open.Length);
                if (!close.Success) continue;
                var bodyStart = open.Index + open.Length;
                var bodyEnd = close.Index;
                ScanBraces(text, bodyStart, bodyEnd, aspOpens, lineStarts, result);
            }
            return result;
        }

        // Espelha AspLexer.EnterScriptTag para a regra ser dona de si em vez de
        // acidente do `runat`: com `language=`, ele decide; sem ele, o servidor
        // assume VBScript e o cliente assume JS.
        private static bool EhVbscript(string tag)
        {
            var lang = LanguageRe.Match(tag);
            if (lang.Success)
                return string.Equals(lang.Groups[1].Value, "vbscript", StringComparison.OrdinalIgnoreCase);
            return RunatServerRe.IsMatch(tag);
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
