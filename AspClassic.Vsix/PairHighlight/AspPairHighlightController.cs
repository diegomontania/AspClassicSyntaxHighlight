using System;
using System.ComponentModel.Composition;
using AspClassic.Core.Model;
using AspClassic.Core.PairFinding;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.PairHighlight
{
    // Escuta o caret e atualiza o AspPairState do buffer de disco com o par
    // sob o cursor (bloco VBScript ou <% %>). A lógica de par é pura no Core
    // (PairFinder, testada); aqui só há mapeamento view -> buffer e cache.
    // Sem imports MEF: o estado viaja na propriedade do buffer.
    [Export(typeof(IWpfTextViewCreationListener))]
    [ContentType("any")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    internal sealed class AspPairHighlightController : IWpfTextViewCreationListener
    {
        private ITextSnapshot _cachedSnapshot;
        private ParseResult _cachedParse;

        public void TextViewCreated(IWpfTextView textView)
        {
            try
            {
                var buffer = FindAspBuffer(textView);
                if (buffer == null) return;
                var state = AspPairState.Get(buffer);
                var view = textView;
                textView.Caret.PositionChanged += (s, e) => UpdatePair(view, buffer, state);
                UpdatePair(view, buffer, state);
            }
            catch
            {
                // R8: falhar sem quebrar o editor
            }
        }

        private void UpdatePair(IWpfTextView view, ITextBuffer buffer, AspPairState state)
        {
            try
            {
                var snapshot = buffer.CurrentSnapshot;
                var caret = view.Caret.Position.BufferPosition;
                var mapped = view.BufferGraph.MapDownToBuffer(
                    caret, PointTrackingMode.Negative, buffer, PositionAffinity.Successor);
                if (!mapped.HasValue) { state.Set(null, null); return; }

                if (_cachedSnapshot != snapshot)
                {
                    _cachedSnapshot = snapshot;
                    _cachedParse = AspParser.Parse(snapshot.GetText());
                }

                var text = snapshot.GetText();
                var (a, b) = PairFinder.Find(text, _cachedParse, mapped.Value.Position);
                state.Set(
                    a.Length > 0 ? new SnapshotSpan(snapshot, a.Start, a.Length) : (SnapshotSpan?)null,
                    b.Length > 0 ? new SnapshotSpan(snapshot, b.Start, b.Length) : (SnapshotSpan?)null);
            }
            catch
            {
                // R8: falhar sem quebrar o editor
            }
        }

        private static ITextBuffer FindAspBuffer(IWpfTextView textView)
        {
            foreach (var buffer in textView.BufferGraph.GetTextBuffers(_ => true))
            {
                if (buffer.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument doc)
                    && doc.FilePath != null
                    && doc.FilePath.EndsWith(".asp", StringComparison.OrdinalIgnoreCase))
                    return buffer;
            }
            return null;
        }
    }
}
