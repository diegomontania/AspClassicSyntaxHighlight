using System;
using System.Collections.Generic;
using System.Linq;
using AspClassic.Core.Model;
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
            if (spans.Count == 0) yield break;
            if (_parseResult == null)
            {
                // Reparse completo por enquanto (6.4: medir antes de otimizar;
                // 0,65 ms por arquivo em média, pior caso 63 ms).
                _parseResult = AspParser.Parse(_buffer.CurrentSnapshot.GetText());
            }
            var snapshot = _buffer.CurrentSnapshot;
            // Filhos antes dos pais (ordem do parse: o fechador do filho vem antes
            // do fechador do pai) pode atrapalhar a árvore do outlining manager.
            // Ordena por início; mesmo início: região maior primeiro (pai antes do filho).
            var ordered = _parseResult.Regions
                .OrderBy(r => r.Start)
                .ThenByDescending(r => r.End);
            foreach (var region in ordered)
            {
                var startLine = snapshot.GetLineFromPosition(Math.Min(region.Start, Math.Max(snapshot.Length - 1, 0)));
                var endLine = snapshot.GetLineFromPosition(Math.Min(region.End, Math.Max(snapshot.Length - 1, 0)));
                if (endLine.End <= startLine.Start) continue;
                var span = new SnapshotSpan(snapshot, Span.FromBounds(startLine.Start, endLine.End));
                if (!spans.IntersectsWith(span)) continue;
                // Texto colapsado: primeira linha útil do bloco + "..."
                var hint = snapshot.GetText(startLine.Start, Math.Min(startLine.Length, 100)).TrimEnd() + " ...";
                // Span colapsado termina ANTES da quebra de linha da última linha
                // do bloco: incluir a quebra cola a linha seguinte ao texto
                // colapsado e o hit-test de mouse do editor (SuggestionService)
                // lança NRE sobre a borda (visto no ActivityLog do VS 2026).
                var collapsedEnd = span.End - (endLine.LineBreakLength > 0 ? endLine.LineBreakLength : 0);
                if (collapsedEnd < span.Start) collapsedEnd = span.Start;
                var collapsed = new SnapshotSpan(span.Start, collapsedEnd);
                yield return new TagSpan<IOutliningRegionTag>(
                    span, new OutliningRegionTag(false, false, hint, collapsed));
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
