using AspClassic.Core.Structure;

namespace AspClassic.Core.Outlining
{
    /// <summary>
    /// Região de colapso convertida para posições de texto plano: o trecho que
    /// some ao colapsar e o bloco inteiro, que aparece na dica do mouse.
    /// O tagger do VSIX mapeia estas posições para o ITextSnapshot.
    /// </summary>
    public struct OutlineSpan
    {
        public OutlineSpan(BlockKind kind, int start, int end, int hintStart, int hintEnd)
        {
            Kind = kind;
            Start = start;
            End = end;
            HintStart = hintStart;
            HintEnd = hintEnd;
        }

        // Tipo do bloco. O tagger usa isto para marcar métodos como região de
        // implementação, que é o que o Collapse to Definitions do editor colapsa.
        public BlockKind Kind { get; }
        public int Start { get; }
        public int End { get; }
        public int HintStart { get; }
        public int HintEnd { get; }
    }
}
