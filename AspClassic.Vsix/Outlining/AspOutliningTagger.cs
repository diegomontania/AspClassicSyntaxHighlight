using System;
using System.Collections.Generic;
using AspClassic.Core.Model;
using AspClassic.Core.Outlining;
using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Tagging;

namespace AspClassic.Vsix.Outlining
{
    internal sealed class AspOutliningTagger : ITagger<IOutliningRegionTag>
    {
        private const string TextoRecolhido = "...";

        private readonly ITextBuffer _buffer;
        private readonly BufferParseCache _cache;

        public AspOutliningTagger(ITextBuffer buffer)
        {
            _buffer = buffer;
            _cache = BufferParseCache.Get(buffer, AspParser.Parse);
            _buffer.Changed += OnBufferChanged;
        }

        public event EventHandler<SnapshotSpanEventArgs> TagsChanged;

        public IEnumerable<ITagSpan<IOutliningRegionTag>> GetTags(NormalizedSnapshotSpanCollection spans)
        {
            // R8: falhar sem quebrar o editor — qualquer exceção vira zero
            // regiões. A lista tem de ser MATERIALIZADA aqui dentro: com
            // "yield return" o try envolveria só a criação do enumerável (um
            // estado preguiçoso que não executa nada) e a exceção só apareceria
            // na enumeração feita pelo agregador do editor, fora de qualquer
            // try — derrubando a atualização do outlining da view inteira.
            List<ITagSpan<IOutliningRegionTag>> result;
            try
            {
                // Sem guard de spans vazio: o outlining manager do VS 2026
                // re-quer com coleção vazia em eventos de view (focus/projeção)
                // e limpa TODAS as regiões se o tagger não devolve nada. Yield
                // completo sempre; o agregador filtra o que não interessa.
                // Reparse completo por enquanto (6.4: medir antes de otimizar;
                // 0,65 ms por arquivo em média, pior caso 63 ms).
                _cache.Get(out var snapshot, out var text, out var parse);
                // Conversão pura vive no Core (OutlineSpanBuilder, testada):
                // o tagger só mapeia posições de texto para o snapshot.
                var outlines = OutlineSpanBuilder.Build(text, parse.AllRegions);
                result = new List<ITagSpan<IOutliningRegionTag>>(outlines.Count);
                foreach (var o in outlines)
                {
                    var span = new SnapshotSpan(snapshot, Span.FromBounds(o.Start, o.End));
                    var dica = new SnapshotSpan(snapshot, Span.FromBounds(o.HintStart, o.HintEnd));
                    // IsImplementation é o que o Edit.CollapseToDefinitions
                    // nativo colapsa (o handler do editor filtra exatamente
                    // por essa flag). Sub/Function/Property são "definições";
                    // If/For/HTML ficam de fora e são expandidos pelo comando.
                    result.Add(new TagSpan<IOutliningRegionTag>(
                        span, new OutliningRegionTag(false, OutlineKinds.IsMethod(o.Kind), TextoRecolhido, dica)));
                }
            }
            catch
            {
                result = new List<ITagSpan<IOutliningRegionTag>>();
            }
            return result;
        }

        private void OnBufferChanged(object sender, TextContentChangedEventArgs e)
        {
            var snapshot = _buffer.CurrentSnapshot;
            TagsChanged?.Invoke(this, new SnapshotSpanEventArgs(new SnapshotSpan(snapshot, 0, snapshot.Length)));
        }
    }
}
