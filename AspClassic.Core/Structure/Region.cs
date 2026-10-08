namespace AspClassic.Core.Structure
{
    public struct Region
    {
        public Region(BlockKind kind, int start, int end, int startLine, int endLine)
        {
            Kind = kind;
            Start = start;
            End = end;
            StartLine = startLine;
            EndLine = endLine;
        }

        public BlockKind Kind { get; }
        public int Start { get; }
        public int End { get; }
        public int Length => End - Start;
        public int StartLine { get; }
        public int EndLine { get; }
    }
}
