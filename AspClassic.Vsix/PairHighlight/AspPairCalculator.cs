using AspClassic.Core.Model;
using AspClassic.Core.PairFinding;
using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;

namespace AspClassic.Vsix.PairHighlight
{
    // Calcula o par sob o caret e publica no AspPairState da VIEW.
    //
    // Existe fora do controller porque DOIS caminhos disparam o cálculo: o
    // caret andando (o controller escuta PositionChanged) e o buffer mudando
    // sem o caret andar — undo, formatação, edição externa — que o tagger
    // detecta em Changed. Sem esse segundo caminho, o par limpo pelo tagger
    // ficaria apagado até o caret se mover (V8).
    //
    // O estado é a propriedade da VIEW, não do buffer: num split (ou view +
    // Peek) há duas views do mesmo .asp com carets independentes, e um estado
    // por buffer faria o par de uma apagar o da outra (V5).
    internal static class AspPairCalculator
    {
        internal static void Update(ITextView view)
        {
            // R8: falhar sem quebrar o editor.
            try
            {
                if (view == null) return;
                if (!AspBufferLocator.TryFind(view, out var buffer, out _)) return;

                var state = AspPairState.Get(view.Properties);
                var caret = view.Caret.Position.BufferPosition;
                // Predecessor, como os outros dois mapeadores de caret do Vsix
                // (AspQuickInfoSource, AspNavigation): em fronteira de projeção
                // Successor resolve para o ponto seguinte e desloca o par.
                var mapped = view.BufferGraph.MapDownToBuffer(
                    caret, PointTrackingMode.Negative, buffer, PositionAffinity.Predecessor);
                if (!mapped.HasValue) { state.Set(null, null); return; }

                var cache = BufferParseCache.Get(buffer, AspParser.Parse);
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
