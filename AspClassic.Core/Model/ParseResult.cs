using System.Collections.Generic;
using AspClassic.Core.Lexing;
using AspClassic.Core.Structure;

namespace AspClassic.Core.Model
{
    public sealed class ParseResult
    {
        public ParseResult(IReadOnlyList<Token> tokens, IReadOnlyList<LineState> lineStates, IReadOnlyList<Region> regions)
        {
            Tokens = tokens;
            LineStates = lineStates;
            Regions = regions;
        }

        public IReadOnlyList<Token> Tokens { get; }
        public IReadOnlyList<LineState> LineStates { get; }
        public IReadOnlyList<Region> Regions { get; }
    }
}
