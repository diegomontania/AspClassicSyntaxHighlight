using System;
using System.Collections.Generic;
using AspClassic.Core.Model;
using AspClassic.Core.Outlining;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Tagging;

namespace AspClassic.Vsix.Outlining
{
    internal sealed class AspOutliningTagger : ITagger<IOutliningRegionTag>
    {
        private readonly ITextBuffer _buffer;
        private ParseResult _parseResult;

        public AspOutliningTagger(ITextBuffer buffer)
        {
            _buffer = buffer;
            _buffer.Changed += OnBufferChanged;
        }

        public event EventHandler<SnapshotSpanEventArgs> TagsChanged;

        public IEnumerable<ITagSpan<IOutliningRegionTag>> GetTags(NormalizedSnapshotSpanCollection spans)
        {
            // R8: falhar sem quebrar o editor — qualquer exceção vira zero regiões.
            try
            {
                return GetTagsCore(spans);
            }
            catch
            {
                return Array.Empty<ITagSpan<IOutliningRegionTag>>();
            }
        }

        private IEnumerable<ITagSpan<IOutliningRegionTag>> GetTagsCore(NormalizedSnapshotSpanCollection spans)
        {
            // Sem guard de spans vazio: o outlining manager do VS 2026 re-quer
            // com coleção vazia em eventos de view (focus/projeção) e limpa
            // TODAS as regiões se o tagger não devolve nada. Yield completo
            // sempre; o agregador filtra o que não interessa.
            var snapshot = _buffer.CurrentSnapshot;
            if (_parseResult == null)
            {
                // Reparse completo por enquanto (6.4: medir antes de otimizar;
                // 0,65 ms por arquivo em média, pior caso 63 ms).
                _parseResult = AspParser.Parse(snapshot.GetText());
            }
            // Conversão pura vive no Core (OutlineSpanBuilder, testada):
            // o tagger só mapeia posições de texto para o snapshot.
            var outlines = OutlineSpanBuilder.Build(snapshot.GetText(), _parseResult.AllRegions);
            foreach (var o in outlines)
            {
                var span = new SnapshotSpan(snapshot, Span.FromBounds(o.Start, o.End));
                var collapsed = new SnapshotSpan(snapshot, Span.FromBounds(o.CollapsedStart, o.CollapsedEnd));
                yield return new TagSpan<IOutliningRegionTag>(
                    span, new OutliningRegionTag(false, false, o.Hint, collapsed));
            }
        }

        private void OnBufferChanged(object sender, TextContentChangedEventArgs e)
        {
            _parseResult = null;
            var snapshot = _buffer.CurrentSnapshot;
            TagsChanged?.Invoke(this, new SnapshotSpanEventArgs(new SnapshotSpan(snapshot, 0, snapshot.Length)));
        }
    }
}
