using System.Collections.Generic;

namespace AspClassic.Core.Lexing
{
    public sealed class LexResult
    {
        public LexResult(IReadOnlyList<Token> tokens, IReadOnlyList<LineState> lineStates)
        {
            Tokens = tokens;
            LineStates = lineStates;
        }

        public IReadOnlyList<Token> Tokens { get; }
        public IReadOnlyList<LineState> LineStates { get; }
    }
}
