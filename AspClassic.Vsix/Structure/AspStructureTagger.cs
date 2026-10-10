using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using AspClassic.Core.Model;
using AspClassic.Core.Structure;
using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Structure
{
    // Guias de estrutura (linhas verticais de bloco): converte as regiões do
    // parser em IStructureTag. O editor desenha as linhas quando a opção
    // "Show structure guide lines" está ligada (Tools > Options > Text
    // Editor > General).
    [Export(typeof(ITaggerProvider))]
    [ContentType("WebForms")]
    [TagType(typeof(IStructureTag))]
    internal sealed class AspStructureTaggerProvider : ITaggerProvider
    {
        public ITagger<T> CreateTagger<T>(ITextBuffer buffer) where T : ITag
        {
            return buffer.Properties.GetOrCreateSingletonProperty(
                () => new AspStructureTagger(buffer)) as ITagger<T>;
        }
    }

    internal sealed class AspStructureTagger : ITagger<IStructureTag>
    {
        private readonly ITextBuffer _buffer;
        private readonly BufferParseCache _cache;

        public AspStructureTagger(ITextBuffer buffer)
        {
            _buffer = buffer;
            // Parse compartilhado por buffer: um por edit, não um por consumidor.
            _cache = BufferParseCache.Get(buffer, AspParser.Parse);
            _buffer.Changed += OnBufferChanged;
        }

        public event EventHandler<SnapshotSpanEventArgs> TagsChanged;

        public IEnumerable<ITagSpan<IStructureTag>> GetTags(NormalizedSnapshotSpanCollection spans)
        {
            // R8: falhar sem quebrar o editor.
            List<ITagSpan<IStructureTag>> result;
            try
            {
                var snapshot = _buffer.CurrentSnapshot;
                _cache.Get(out _, out var text, out var parse);
                result = new List<ITagSpan<IStructureTag>>();
                var guides = StructureGuideBuilder.Build(text, parse.AllRegions);
                foreach (var g in guides)
                {
                    var span = new SnapshotSpan(snapshot, new Span(g.Outlining.Start, g.Outlining.Length));
                    if (!spans.IntersectsWith(span)) continue;
                    result.Add(new TagSpan<IStructureTag>(
                        span, new AspStructureTag(snapshot, g)));
                }
            }
            catch
            {
                result = new List<ITagSpan<IStructureTag>>();
            }
            return result;
        }

        private void OnBufferChanged(object sender, TextContentChangedEventArgs e)
        {
            var snapshot = _buffer.CurrentSnapshot;
            TagsChanged?.Invoke(this, new SnapshotSpanEventArgs(new SnapshotSpan(snapshot, 0, snapshot.Length)));
        }
    }

    internal sealed class AspStructureTag : IStructureTag
    {
        private readonly StructureGuide _guide;
        private readonly string _collapsedForm;

        public AspStructureTag(ITextSnapshot snapshot, StructureGuide guide)
        {
            Snapshot = snapshot;
            _guide = guide;
            var header = new SnapshotSpan(snapshot, new Span(guide.Header.Start, guide.Header.Length)).GetText().TrimEnd();
            _collapsedForm = header.Length > 0 ? header + " ..." : "...";
        }

        public ITextSnapshot Snapshot { get; }
        public Span? OutliningSpan => new Span(_guide.Outlining.Start, _guide.Outlining.Length);
        public Span? HeaderSpan => new Span(_guide.Header.Start, _guide.Header.Length);
        public Span? GuideLineSpan => new Span(_guide.GuideLine.Start, _guide.GuideLine.Length);
        public int? GuideLineHorizontalAnchorPoint => _guide.Anchor;
        public string Type => "Structural";
        // O outlining já vem do AspOutliningTagger; IsCollapsible=true aqui
        // faria o VS converter este tag em OUTRA região de colapso sobre a
        // mesma função (dois cliques para expandir, linha seguinte colada).
        public bool IsCollapsible => false;
        public bool IsDefaultCollapsed => false;
        public bool IsImplementation => false;
        public object GetCollapsedForm() => _collapsedForm;
        public object GetCollapsedHintForm() => _collapsedForm;
    }
}
