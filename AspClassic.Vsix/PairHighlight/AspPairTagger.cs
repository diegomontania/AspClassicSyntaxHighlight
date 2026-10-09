using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Tagging;

namespace AspClassic.Vsix.PairHighlight
{
    // Lê o par atual do AspPairState e devolve os TextMarkerTags.
    // O AspPairHighlightController atualiza o estado conforme o caret; qualquer
    // mudança de buffer limpa (spans de snapshot velho não valem mais).
    internal sealed class AspPairTagger : ITagger<TextMarkerTag>
    {
        private readonly ITextBuffer _buffer;
        private readonly AspPairState _state;

        public AspPairTagger(ITextBuffer buffer)
        {
            _buffer = buffer;
            _state = AspPairState.Get(buffer);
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
            _state.Set(null, null);
            var snapshot = _buffer.CurrentSnapshot;
            TagsChanged?.Invoke(this, new SnapshotSpanEventArgs(new SnapshotSpan(snapshot, 0, snapshot.Length)));
        }
    }
}
