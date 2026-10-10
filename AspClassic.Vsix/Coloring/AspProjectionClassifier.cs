using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using AspClassic.Core.Coloring;
using AspClassic.Core.Model;
using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Coloring
{
    // Classifier rico (documento asp-classic-support §4/§5/§7): roda no buffer
    // VISUAL (WebFormsProjection) — é dele que a view renderiza a
    // classificação. Tokens sem categoria (HTML) não recebem span: o
    // colorizer legado segue pintando o HTML por baixo.
    [Export(typeof(IClassifierProvider))]
    [ContentType("WebFormsProjection")]
    [Order(Before = "Default Priority")]
    internal sealed class AspProjectionClassifierProvider : IClassifierProvider
    {
        private readonly IClassificationTypeRegistryService _registry;

        [ImportingConstructor]
        internal AspProjectionClassifierProvider(IClassificationTypeRegistryService registry)
        {
            _registry = registry;
        }

        public IClassifier GetClassifier(ITextBuffer buffer)
        {
            return new AspProjectionClassifier(buffer, _registry);
        }
    }

    internal sealed class AspProjectionClassifier : IClassifier
    {
        private readonly ITextBuffer _buffer;
        private readonly IClassificationTypeRegistryService _registry;
        private readonly BufferParseCache _cache;
        private ITextSnapshot _cachedSnapshot;
        private IReadOnlyList<ClassifiedToken> _cachedTokens;

        public AspProjectionClassifier(ITextBuffer buffer, IClassificationTypeRegistryService registry)
        {
            _buffer = buffer;
            _registry = registry;
            _cache = BufferParseCache.Get(buffer, AspParser.Parse);
            // A projeção do WebForms reconstrói (rebuilds) sem avisar o
            // agregador; sem isto, os spans ficam velhos e algumas palavras
            // perdem a cor até outro documento forçar repaint.
            _buffer.Changed += (s, e) =>
            {
                _cachedSnapshot = null;
                ClassificationChanged?.Invoke(this,
                    new ClassificationChangedEventArgs(new SnapshotSpan(
                        _buffer.CurrentSnapshot, 0, _buffer.CurrentSnapshot.Length)));
            };
        }

        public event EventHandler<ClassificationChangedEventArgs> ClassificationChanged;

        public IList<ClassificationSpan> GetClassificationSpans(SnapshotSpan span)
        {
            // R8: falhar sem quebrar o editor.
            try
            {
                var snapshot = _buffer.CurrentSnapshot;
                // Cache por snapshot: a classificação é consultada por
                // viewport a cada scroll — parse por query travava o scroll.
                if (_cachedSnapshot != snapshot)
                {
                    _cachedSnapshot = snapshot;
                    _cache.Get(out _, out var text, out var parse);
                    _cachedTokens = AspTokenClassifier.Classify(parse, text);
                }
                var result = new List<ClassificationSpan>(256);
                foreach (var token in _cachedTokens)
                {
                    var start = token.Start;
                    var end = start + token.Length;
                    if (end <= span.Start.Position || start >= span.End.Position) continue;
                    var type = TypeFor(token.Category);
                    if (type == null) continue;
                    result.Add(new ClassificationSpan(new SnapshotSpan(snapshot, start, token.Length), type));
                }
                return result;
            }
            catch
            {
                return new List<ClassificationSpan>();
            }
        }

        private IClassificationType TypeFor(AspTokenCategory category)
        {
            if (_registry == null) return null;
            // Nome do tipo mora no enum (Core); este module não decide mais cor.
            var name = AspTokenCategoryNames.TypeNameFor(category);
            return name == null ? null : _registry.GetClassificationType(name);
        }
    }
}
