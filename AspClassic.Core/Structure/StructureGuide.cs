using System;
using System.Collections.Generic;
using System.Linq;

namespace AspClassic.Core.Structure
{
    // Guias de estrutura (linhas verticais que mostram o começo e o fim de
    // cada bloco): dados puros derivados das regiões. O VSIX converte em
    // IStructureTag, e o editor desenha as linhas (se "Show structure guide
    // lines" estiver ligado). O span da guia vai do fim da linha do abridor
    // até o fim da linha do fechador; a âncora horizontal é a coluna do
    // abridor (indentação do bloco).
    // Faixa de texto [Start, End) — netstandard2.0 não tem Span<T> na BCL.
    public struct TextRange
    {
        public TextRange(int start, int end)
        {
            Start = start;
            End = end;
        }

        public int Start { get; }
        public int End { get; }
        public int Length => End - Start;
    }

    public sealed class StructureGuide
    {
        public StructureGuide(TextRange header, TextRange guideLine, TextRange outlining, int anchor)
        {
            Header = header;
            GuideLine = guideLine;
            Outlining = outlining;
            Anchor = anchor;
        }

        public TextRange Header { get; }
        public TextRange GuideLine { get; }
        public TextRange Outlining { get; }
        public int Anchor { get; }
    }

    public static class StructureGuideBuilder
    {
        public static IReadOnlyList<StructureGuide> Build(string text, IReadOnlyList<Region> regions)
        {
            var result = new List<StructureGuide>();
            if (regions == null || text == null) return result;
            var lineStarts = ComputeLineStarts(text);

            foreach (var region in regions)
            {
                var clamp = Math.Max(text.Length - 1, 0);
                var startPos = Math.Min(region.Start, clamp);
                var endPos = Math.Min(region.End, clamp);
                var startLine = GetLine(lineStarts, startPos);
                var endLine = GetLine(lineStarts, endPos);

                var headerStart = lineStarts[startLine];
                var headerEnd = LineTextEnd(text, startLine, lineStarts);
                if (headerEnd <= headerStart) continue;
                if (startLine == endLine) continue; // bloco de uma linha: sem guia

                // A guia começa no TOPO da linha do abridor (a linha abraça a
                // palavra-chave de abertura; começar na linha seguinte deixava
                // um vão sob o abridor).
                var guideStart = headerStart;
                var guideEnd = LineTextEnd(text, endLine, lineStarts);
                if (guideEnd <= guideStart) continue;

                var firstNonWhite = FirstNonWhitespace(text, headerStart, headerEnd);

                result.Add(new StructureGuide(
                    header: new TextRange(headerStart, headerEnd),
                    guideLine: new TextRange(guideStart, guideEnd),
                    outlining: new TextRange(headerStart, guideEnd),
                    // Posição ABSOLUTA no buffer (o editor trata a âncora como
                    // SnapshotPoint, não como coluna — coluna relativa fazia a
                    // linha nascer no início do arquivo).
                    anchor: firstNonWhite));
            }
            return result;
        }

        private static int[] ComputeLineStarts(string text)
        {
            var starts = new List<int> { 0 };
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n') starts.Add(i + 1);
            }
            return starts.ToArray();
        }

        private static int GetLine(int[] lineStarts, int position)
        {
            int lo = 0, hi = lineStarts.Length - 1;
            while (lo < hi)
            {
                var mid = (lo + hi + 1) / 2;
                if (lineStarts[mid] <= position) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        // Coluna do primeiro caractere não-branco da linha: a guia alinha com
        // o INÍCIO do statement ("Private Function", "<% If"), não com a
        // palavra-chave do bloco.
        private static int FirstNonWhitespace(string text, int lineStart, int lineEnd)
        {
            for (int i = lineStart; i < lineEnd; i++)
            {
                if (text[i] != ' ' && text[i] != '\t') return i;
            }
            return lineStart;
        }

        // Fim do TEXTO da linha (sem a quebra).
        private static int LineTextEnd(string text, int line, int[] lineStarts)
        {
            var end = line + 1 < lineStarts.Length ? lineStarts[line + 1] : text.Length;
            if (end > lineStarts[line] && text[end - 1] == '\n')
            {
                end--;
                if (end > lineStarts[line] && text[end - 1] == '\r') end--;
            }
            return end;
        }
    }
}
