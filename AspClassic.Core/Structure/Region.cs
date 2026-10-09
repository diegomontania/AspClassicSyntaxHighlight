namespace AspClassic.Core.Structure
{
    public struct Region
    {
        public Region(BlockKind kind, int start, int end, int startLine, int endLine, int openerEnd, int closerStart)
        {
            Kind = kind;
            Start = start;
            End = end;
            StartLine = startLine;
            EndLine = endLine;
            OpenerEnd = openerEnd;
            CloserStart = closerStart;
        }

        public BlockKind Kind { get; }
        public int Start { get; }
        public int End { get; }
        public int Length => End - Start;
        public int StartLine { get; }
        public int EndLine { get; }

        // Spans exatos das palavras-chave do par (Marco 4: marcação de pares).
        // Start..OpenerEnd = abridor (ex.: "Function"); CloserStart..End =
        // fechador (ex.: "End Function" ou "Next").
        public int OpenerEnd { get; }
        public int CloserStart { get; }
    }
}
