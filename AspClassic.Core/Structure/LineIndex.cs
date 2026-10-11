using System.Collections.Generic;

namespace AspClassic.Core.Structure
{
    /// <summary>
    /// Índice de início de cada linha do texto: "a\n" produz [0, 2] — a última
    /// entrada é a linha vazia final, como no ITextSnapshot.
    ///
    /// Existia replicado em OutlineSpanBuilder e StructureGuide, e os dois
    /// scanners de região precisavam do mesmo para pararem de contar '\n' desde
    /// o início do arquivo a cada tag/chave (O(tags × tamanho), medido:
    /// 8000 tags saltavam de 6 ms para 2,1 s por varredura, a cada keystroke).
    /// </summary>
    internal static class LineIndex
    {
        internal static int[] Starts(string text)
        {
            var starts = new List<int> { 0 };
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n') starts.Add(i + 1);
            }
            return starts.ToArray();
        }

        /// <summary>
        /// Índice 0-based da linha que contém <paramref name="position"/> (maior
        /// início de linha que não passa dela). Somar 1 dá o número de linha.
        /// </summary>
        internal static int Of(int[] lineStarts, int position)
        {
            int lo = 0, hi = lineStarts.Length - 1;
            while (lo < hi)
            {
                var mid = (lo + hi + 1) / 2;
                if (lineStarts[mid] <= position) lo = mid; else hi = mid - 1;
            }
            return lo;
        }
    }
}
