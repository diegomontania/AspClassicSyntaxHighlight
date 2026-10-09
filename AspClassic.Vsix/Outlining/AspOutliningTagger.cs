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
        private int _probeVersion = -1;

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
            // TODAS as regiões se o tagger não devolve nada (RegionsChanged
            // seguido de GetAllRegions=0, capturado em probe). Yield completo
            // sempre; o agregador filtra o que não interessa.
            var snapshot = _buffer.CurrentSnapshot;
            if (_probeVersion != snapshot.Version.VersionNumber)
            {
                _probeVersion = snapshot.Version.VersionNumber;
                var req = spans.Count == 0 ? "(empty)" : $"{spans.Count} [{spans[0].Start.Position}-{spans[spans.Count - 1].End.Position}]";
                try
                {
                    System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AspClassicDiag.log"),
                        $"{DateTime.Now:O} tagger GetTags ver={snapshot.Version.VersionNumber} requested={req}{Environment.NewLine}");
                }
                catch
                {
                    // diagnóstico nunca pode quebrar o editor
                }
            }
            if (_parseResult == null)
            {
                // Reparse completo por enquanto (6.4: medir antes de otimizar;
                // 0,65 ms por arquivo em média, pior caso 63 ms).
                _parseResult = AspParser.Parse(snapshot.GetText());
            }
            // Conversão pura vive no Core (OutlineSpanBuilder, testada):
            // o tagger só mapeia posições de texto para o snapshot.
            // Sem filtro por spans pedidos: o outlining manager do VS 2026
            // re-quer com ranges parciais e trata região ausente como removida
            // (pai aninhado perde glifo, colapso desfaz). Yield completo mantém
            // a árvore consistente em toda query; o agregador filtra.
            var outlines = OutlineSpanBuilder.Build(snapshot.GetText(), _parseResult.Regions);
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
