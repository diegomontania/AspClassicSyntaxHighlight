using AspClassic.Core.Structure;

namespace AspClassic.Core.Outlining
{
    /// <summary>
    /// Região de colapso convertida para posições de texto plano: span do bloco
    /// expandido para linhas inteiras + span colapsado + texto de dica.
    /// O tagger do VSIX mapeia estas posições para o ITextSnapshot.
    /// </summary>
    public struct OutlineSpan
    {
        public OutlineSpan(BlockKind kind, int start, int end, int collapsedStart, int collapsedEnd, string hint)
        {
            Kind = kind;
            Start = start;
            End = end;
            CollapsedStart = collapsedStart;
            CollapsedEnd = collapsedEnd;
            Hint = hint;
        }

        // Tipo do bloco. O tagger usa isto para marcar métodos como região de
        // implementação, que é o que o Collapse to Definitions do editor colapsa.
        public BlockKind Kind { get; }
        public int Start { get; }
        public int End { get; }
        public int CollapsedStart { get; }
        public int CollapsedEnd { get; }
        public string Hint { get; }
    }
}
