namespace AspClassic.Core.Lexing
{
    public sealed class Token
    {
        public Token(TokenKind kind, int start, int length, int line, string text = null, bool isContinuation = false, bool isDotAdjacent = false)
        {
            Kind = kind;
            Start = start;
            Length = length;
            Line = line;
            Text = text;
            IsContinuation = isContinuation;
            IsDotAdjacent = isDotAdjacent;
        }

        public TokenKind Kind { get; }
        public int Start { get; }
        public int Length { get; }
        public int End => Start + Length;
        public int Line { get; }
        public string Text { get; }      // Keyword/Identifier: minúsculas
        public bool IsContinuation { get; } // só NewLine
        // Invariante do lexer: o caractere imediatamente anterior é "."
        // (dono da adjacência do ponto; consumidores só leem).
        public bool IsDotAdjacent { get; }
    }
}
