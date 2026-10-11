using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Tagging;

namespace AspClassic.Vsix.PairHighlight
{
    // Lê o par atual do AspPairState e devolve os TextMarkerTags.
    // Um tagger por VIEW; o estado vive na propriedade da MESMA view, então o
    // par de uma não aparece na outra quando o mesmo .asp está no split.
    //
    // Spans de snapshot velho não valem mais, então toda mudança de buffer
    // recalcula o par no caret atual (AspPairCalculator) antes de avisar: sem
    // isso, edição que muda o buffer SEM mover o caret (undo, formatação,
    // edição externa) deixaria o destaque apagado até o caret andar.
    internal sealed class AspPairTagger : ITagger<TextMarkerTag>
    {
        private readonly ITextBuffer _buffer;
        private readonly ITextView _view;
        private readonly AspPairState _state;

        public AspPairTagger(ITextBuffer buffer, ITextView view)
        {
            _buffer = buffer;
            _view = view;
            _state = AspPairState.Get(view.Properties);
            _state.Changed += OnStateChanged;
            _buffer.Changed += OnBufferChanged;
        }

        public event EventHandler<SnapshotSpanEventArgs> TagsChanged;

        public IEnumerable<ITagSpan<TextMarkerTag>> GetTags(NormalizedSnapshotSpanCollection spans)
        {
            // R8: falhar sem quebrar o editor.
            List<ITagSpan<TextMarkerTag>> result;
            try
            {
                result = new List<ITagSpan<TextMarkerTag>>(2);
                foreach (var span in new[] { _state.First, _state.Second })
                {
                    if (span.HasValue && spans.IntersectsWith(span.Value))
                        result.Add(new TagSpan<TextMarkerTag>(
                            span.Value, new TextMarkerTag(AspPairMarkerFormat.FormatName)));
                }
            }
            catch
            {
                result = new List<ITagSpan<TextMarkerTag>>();
            }
            return result;
        }

        private void OnStateChanged(object sender, EventArgs e)
        {
            // Sempre sobre o snapshot inteiro: ao limpar o par, um range
            // vazio (ou cobrindo só o novo par) não invalida os markers
            // antigos e o destaque fica preso na tela.
            var snapshot = _buffer.CurrentSnapshot;
            TagsChanged?.Invoke(this, new SnapshotSpanEventArgs(new SnapshotSpan(snapshot, 0, snapshot.Length)));
        }

        private void OnBufferChanged(object sender, TextContentChangedEventArgs e)
        {
            // Limpar não basta (V8): undo, formatação e edição externa mudam o
            // buffer SEM mover o caret, e o par ficaria apagado até o caret
            // andar. O Update sempre publica no estado — inclusive limpando —
            // e o estado avisa; avisar de novo aqui faria dois TagsChanged
            // (dois passes do editor) por edição.
            AspPairCalculator.Update(_view);
        }
    }
}
