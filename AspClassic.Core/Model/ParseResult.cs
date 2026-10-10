using System.Collections.Generic;
using AspClassic.Core.Lexing;
using AspClassic.Core.Structure;

namespace AspClassic.Core.Model
{
    public sealed class ParseResult
    {
        public ParseResult(IReadOnlyList<Token> tokens, IReadOnlyList<LineState> lineStates,
            IReadOnlyList<Region> regions, IReadOnlyList<Region> htmlRegions,
            IReadOnlyList<Region> jsRegions)
        {
            Tokens = tokens;
            LineStates = lineStates;
            Regions = regions;
            HtmlRegions = htmlRegions;
            JsRegions = jsRegions;

            // Composta UMA vez: consumidores (tags/outlining) leem por edit.
            var all = new List<Region>(regions.Count + htmlRegions.Count + jsRegions.Count);
            all.AddRange(regions);
            all.AddRange(htmlRegions);
            all.AddRange(jsRegions);
            AllRegions = all;
        }

        public IReadOnlyList<Token> Tokens { get; }
        public IReadOnlyList<LineState> LineStates { get; }

        // Regiões VBScript (contrato dos goldens).
        public IReadOnlyList<Region> Regions { get; }

        // Pares de tags HTML (Marco 8, R3-safe). Separado para não mudar o
        // contrato de Regions.
        public IReadOnlyList<Region> HtmlRegions { get; }

        // Chaves JS em <script> de cliente (Marco 8, R7 mínimo).
        public IReadOnlyList<Region> JsRegions { get; }

        public IReadOnlyList<Region> AllRegions { get; }
    }
}
