using System;
using System.Collections.Generic;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;
using AspClassic.Core.Structure;

namespace AspClassic.Core.PairFinding
{
    /// <summary>
    /// Marcação de pares (Marco 4): dado o caret, devolve o par de spans a
    /// destacar — abridor/fechador do bloco VBScript sob o cursor, ou os
    /// delimitadores &lt;% %&gt;. Puro e testável; o VSIX só renderiza.
    /// </summary>
    public struct PairSpan
    {
        public PairSpan(int start, int length)
        {
            Start = start;
            Length = length;
        }

        public int Start { get; }
        public int Length { get; }
        public int End => Start + Length;
    }

    public static class PairFinder
    {
        public static (PairSpan first, PairSpan second) Find(string text, ParseResult parse, int caret)
        {
            // text.Length era desreferenciado sem guarda: só parse era checado,
            // e o NRE subia cru para o chamador. Mesma simetria do resto do Core.
            if (parse == null || text == null) return default;
            if (caret < 0 || caret >= text.Length) return default;

            var block = FindBlockPair(text, parse.Regions, caret);
            if (block.first.Length > 0) return block;

            return FindAspDelimiterPair(text, parse.Tokens, caret);
        }

        private static (PairSpan first, PairSpan second) FindBlockPair(string text, IReadOnlyList<Region> regions, int caret)
        {
            Region? best = null;
            foreach (var r in regions)
            {
                if (!OnPairLine(text, r.Start, caret) && !OnPairLine(text, r.CloserStart, caret))
                    continue;
                // Bloco mais interno vence (aninhamento).
                if (best == null || r.Length < best.Value.Length) best = r;
            }
            if (best == null) return default;
            var region = best.Value;
            if (OnPairLine(text, region.Start, caret))
                return (
                    new PairSpan(region.Start, region.OpenerEnd - region.Start),
                    new PairSpan(region.CloserStart, region.End - region.CloserStart));
            return (
                new PairSpan(region.CloserStart, region.End - region.CloserStart),
                new PairSpan(region.Start, region.OpenerEnd - region.Start));
        }

        // Caret na linha da palavra-chave do par (linha inteira do abridor ou
        // do fechador).
        private static bool OnPairLine(string text, int wordStart, int caret)
        {
            var lineStart = text.LastIndexOf('\n', Math.Max(wordStart - 1, 0)) + 1;
            var lineEnd = text.IndexOf('\n', wordStart);
            if (lineEnd < 0) lineEnd = text.Length;
            return caret >= lineStart && caret < lineEnd;
        }

        private static (PairSpan, PairSpan) FindAspDelimiterPair(string text, IReadOnlyList<Token> tokens, int caret)
        {
            // <%%> como par: do AspOpen sob o cursor, casa o AspClose por
            // profundidade (lexer já resolve strings/comentários — R4/R5).
            for (int i = 0; i < tokens.Count; i++)
            {
                var t = tokens[i];
                if (t.Kind == TokenKind.AspOpen && caret >= t.Start && caret < t.End)
                {
                    int depth = 0;
                    for (int j = i; j < tokens.Count; j++)
                    {
                        var u = tokens[j];
                        if (u.Kind == TokenKind.AspOpen) depth++;
                        else if (u.Kind == TokenKind.AspClose && --depth == 0)
                            return (new PairSpan(t.Start, t.Length), new PairSpan(u.Start, u.Length));
                    }
                    return default;
                }
                if (t.Kind == TokenKind.AspClose && caret >= t.Start && caret < t.End)
                {
                    int depth = 0;
                    for (int j = i; j >= 0; j--)
                    {
                        var u = tokens[j];
                        if (u.Kind == TokenKind.AspClose) depth++;
                        else if (u.Kind == TokenKind.AspOpen && --depth == 0)
                            return (new PairSpan(t.Start, t.Length), new PairSpan(u.Start, u.Length));
                    }
                    return default;
                }
            }
            return default;
        }
    }
}
