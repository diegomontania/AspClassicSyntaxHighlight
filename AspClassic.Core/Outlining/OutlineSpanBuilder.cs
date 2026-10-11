using System;
using System.Collections.Generic;
using AspClassic.Core.Structure;

namespace AspClassic.Core.Outlining
{
    /// <summary>
    /// Conversão pura de Region em OutlineSpan — a mesma que o tagger fazia com
    /// ITextSnapshot.GetLineFromPosition. Regras (espelham o editor):
    /// 1. O span cobre linhas inteiras: da primeira linha de Region.Start até o
    ///    fim da linha de Region.End, incluindo a quebra de linha.
    /// 2. O span colapsado termina ANTES da quebra de linha da última linha do
    ///    bloco: incluir a quebra cola a linha seguinte ao texto colapsado e o
    ///    hit-test de mouse do editor lança NRE sobre a borda (VS 2026).
    /// 3. Posições são clampadas a [0, text.Length - 1] (comportamento do
    ///    snapshot do editor para posições no fim do buffer).
    /// 4. Bloco degenerado (span vazio) não gera outline.
    /// </summary>
    public static class OutlineSpanBuilder
    {
        public static IReadOnlyList<OutlineSpan> Build(string text, IReadOnlyList<Region> regions)
        {
            // text.Length era avaliado sem guarda de text, assimétrico com
            // regions ao lado e com StructureGuideBuilder.Build.
            if (regions == null || regions.Count == 0 || text == null || text.Length == 0)
                return Array.Empty<OutlineSpan>();

            var lineStarts = ComputeLineStarts(text);
            var result = new List<OutlineSpan>(regions.Count);
            foreach (var region in regions)
            {
                var clamp = text.Length - 1;
                var startLine = GetLine(lineStarts, Math.Min(region.Start, clamp));
                var endLine = GetLine(lineStarts, Math.Min(region.End, clamp));

                var spanStart = lineStarts[startLine];
                var spanEnd = endLine + 1 < lineStarts.Length ? lineStarts[endLine + 1] : text.Length;
                if (spanEnd <= spanStart) continue;

                var startLineEnd = startLine + 1 < lineStarts.Length ? lineStarts[startLine + 1] : text.Length;
                var startLineLength = startLineEnd - spanStart - LineBreakLength(text, spanStart, startLineEnd);
                var hint = text.Substring(spanStart, Math.Min(startLineLength, 100)).TrimEnd() + " ...";

                var endLineBreak = LineBreakLength(text, lineStarts[endLine], spanEnd);
                var collapsedEnd = spanEnd - (endLineBreak > 0 ? endLineBreak : 0);
                if (collapsedEnd < spanStart) collapsedEnd = spanStart;

                result.Add(new OutlineSpan(spanStart, spanEnd, spanStart, collapsedEnd, hint));
            }
            return result;
        }

        private static int[] ComputeLineStarts(string text)
        {
            // Índice de início de cada linha; "a\n" produz [0, 2] — a última
            // entrada é a linha vazia final, como no ITextSnapshot.
            var starts = new List<int> { 0 };
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n') starts.Add(i + 1);
            }
            return starts.ToArray();
        }

        private static int GetLine(int[] lineStarts, int position)
        {
            // Maior linha cujo início é <= position (upper bound).
            int lo = 0, hi = lineStarts.Length - 1;
            while (lo < hi)
            {
                var mid = (lo + hi + 1) / 2;
                if (lineStarts[mid] <= position) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        private static int LineBreakLength(string text, int lineStart, int lineEnd)
        {
            if (lineEnd > lineStart && text[lineEnd - 1] == '\n')
                return lineEnd - 1 > lineStart && text[lineEnd - 2] == '\r' ? 2 : 1;
            return 0;
        }
    }
}
