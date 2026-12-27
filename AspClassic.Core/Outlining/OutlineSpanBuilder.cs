using System;
using System.Collections.Generic;
using AspClassic.Core.Structure;

namespace AspClassic.Core.Outlining
{
    /// <summary>
    /// Conversão pura de Region em OutlineSpan — a mesma que o tagger fazia com
    /// ITextSnapshot.GetLineFromPosition. Regras (espelham o editor):
    /// 1. O span vai do fim do texto da primeira linha até o FIM da linha de
    ///    Region.End. A primeira linha fica visível, como no C#: se entrasse, o
    ///    editor a redesenharia na caixa do "...", deslocada e sem cores.
    /// 2. A quebra depois do fechador fica FORA do span. Incluí-la elide o
    ///    terminador junto com o bloco e a linha seguinte é renderizada ao lado
    ///    do "...", na mesma linha visual (medido no WebForms e no JS).
    /// 3. Posições são clampadas a [0, text.Length - 1] (comportamento do
    ///    snapshot do editor para posições no fim do buffer).
    /// 4. Bloco de uma linha só não gera outline: não sobra nada para esconder.
    /// </summary>
    public static class OutlineSpanBuilder
    {
        public static IReadOnlyList<OutlineSpan> Build(string text, IReadOnlyList<Region> regions)
        {
            // text.Length era avaliado sem guarda de text, assimétrico com
            // regions ao lado e com StructureGuideBuilder.Build.
            if (regions == null || regions.Count == 0 || text == null || text.Length == 0)
                return Array.Empty<OutlineSpan>();

            var lineStarts = LineIndex.Starts(text);
            var result = new List<OutlineSpan>(regions.Count);
            foreach (var region in regions)
            {
                var clamp = text.Length - 1;
                var startLine = LineIndex.Of(lineStarts, Math.Min(region.Start, clamp));
                var endLine = LineIndex.Of(lineStarts, Math.Min(region.End, clamp));

                if (endLine <= startLine) continue;

                var hintStart = lineStarts[startLine];
                var lastLineEnd = endLine + 1 < lineStarts.Length ? lineStarts[endLine + 1] : text.Length;
                // A quebra depois do fechador NÃO entra no span: o editor elide
                // o span inteiro, e elidir o terminador cola o próximo texto ao
                // "..." (mesma linha visual) em vez de deixá-lo na linha de baixo.
                var spanEnd = lastLineEnd - LineBreakLength(text, lineStarts[endLine], lastLineEnd);

                // A quebra e os espaços no fim da primeira linha entram no span,
                // para o "..." encostar no código.
                var spanStart = lineStarts[startLine + 1];
                while (spanStart > hintStart && char.IsWhiteSpace(text[spanStart - 1])) spanStart--;

                result.Add(new OutlineSpan(region.Kind, spanStart, spanEnd, hintStart, spanEnd));
            }
            return result;
        }

        private static int LineBreakLength(string text, int lineStart, int lineEnd)
        {
            if (lineEnd > lineStart && text[lineEnd - 1] == '\n')
                return lineEnd - 1 > lineStart && text[lineEnd - 2] == '\r' ? 2 : 1;
            return 0;
        }
    }
}
