using System;
using System.ComponentModel.Composition;
using AspClassic.Core.Model;
using AspClassic.Core.PairFinding;
using AspClassic.Vsix.Support;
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
                if (!AspBufferLocator.TryFind(textView, out var buffer, out _)) return;
                var cache = BufferParseCache.Get(buffer, AspParser.Parse);
                var state = AspPairState.Get(buffer);
                var view = textView;
                textView.Caret.PositionChanged += (s, e) => UpdatePair(view, cache, state);
                UpdatePair(view, cache, state);
            }
            catch
            {
                // R8: falhar sem quebrar o editor
            }
        }

        private void UpdatePair(IWpfTextView view, BufferParseCache cache, AspPairState state)
        {
            try
            {
                var snapshot = view.TextSnapshot;
                var caret = view.Caret.Position.BufferPosition;
                var buffer = cache.Buffer;
                var mapped = view.BufferGraph.MapDownToBuffer(
                    caret, PointTrackingMode.Negative, buffer, PositionAffinity.Successor);
                if (!mapped.HasValue) { state.Set(null, null); return; }

                cache.Get(out var bufferSnapshot, out var text, out var parse);
                var (a, b) = PairFinder.Find(text, parse, mapped.Value.Position);
                state.Set(
                    a.Length > 0 ? new SnapshotSpan(bufferSnapshot, a.Start, a.Length) : (SnapshotSpan?)null,
                    b.Length > 0 ? new SnapshotSpan(bufferSnapshot, b.Start, b.Length) : (SnapshotSpan?)null);
            }
            catch
            {
                // R8: falhar sem quebrar o editor
            }
        }
    }
}
