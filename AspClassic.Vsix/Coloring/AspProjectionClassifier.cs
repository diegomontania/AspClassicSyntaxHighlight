using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using AspClassic.Core.Coloring;
using AspClassic.Core.Model;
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
        private ITextSnapshot _cachedSnapshot;
        private IReadOnlyList<ClassifiedToken> _cachedTokens;

        public AspProjectionClassifier(ITextBuffer buffer, IClassificationTypeRegistryService registry)
        {
            _buffer = buffer;
            _registry = registry;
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
                    var text = snapshot.GetText();
                    _cachedTokens = AspTokenClassifier.Classify(
                        AspParser.Parse(text), text);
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
            switch (category)
            {
                case AspTokenCategory.ControlFlow: return _registry.GetClassificationType(AspClassificationTypes.KeywordControl);
                case AspTokenCategory.VbKeyword: return _registry.GetClassificationType(AspClassificationTypes.KeywordDeclaration);
                case AspTokenCategory.Modifier: return _registry.GetClassificationType(AspClassificationTypes.KeywordModifier);
                case AspTokenCategory.ConstantLanguage: return _registry.GetClassificationType(AspClassificationTypes.ConstantLanguage);
                case AspTokenCategory.Operator: return _registry.GetClassificationType(AspClassificationTypes.Operator);
                case AspTokenCategory.VbString: return _registry.GetClassificationType(AspClassificationTypes.VbString);
                case AspTokenCategory.VbComment: return _registry.GetClassificationType(AspClassificationTypes.VbComment);
                case AspTokenCategory.VbNumber: return _registry.GetClassificationType(AspClassificationTypes.VbNumber);
                case AspTokenCategory.FunctionName: return _registry.GetClassificationType(AspClassificationTypes.FunctionName);
                case AspTokenCategory.AspObject: return _registry.GetClassificationType(AspClassificationTypes.IntrinsicObject);
                case AspTokenCategory.IntrinsicCollection: return _registry.GetClassificationType(AspClassificationTypes.IntrinsicCollection);
                case AspTokenCategory.IntrinsicMember: return _registry.GetClassificationType(AspClassificationTypes.IntrinsicMember);
                case AspTokenCategory.IntrinsicActionMember: return _registry.GetClassificationType(AspClassificationTypes.IntrinsicActionMember);
                case AspTokenCategory.BuiltinFunction: return _registry.GetClassificationType(AspClassificationTypes.BuiltinFunction);
                case AspTokenCategory.BuiltinConstant: return _registry.GetClassificationType(AspClassificationTypes.BuiltinConstant);
                case AspTokenCategory.EventHandler: return _registry.GetClassificationType(AspClassificationTypes.EventHandler);
                case AspTokenCategory.Variable: return _registry.GetClassificationType(AspClassificationTypes.Variable);
                case AspTokenCategory.AspDelimiter: return _registry.GetClassificationType(AspClassificationTypes.Delimiter);
                default: return null;
            }
        }
    }
}
