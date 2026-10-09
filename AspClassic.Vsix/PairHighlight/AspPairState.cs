using System;
using Microsoft.VisualStudio.Text;

namespace AspClassic.Vsix.PairHighlight
{
    // Estado do par por buffer: o controller escreve, o tagger lê. Evita
    // import MEF de classe internal (composição falha sem export do contrato).
    internal sealed class AspPairState
    {
        public SnapshotSpan? First { get; private set; }
        public SnapshotSpan? Second { get; private set; }

        public event EventHandler Changed;

        public void Set(SnapshotSpan? first, SnapshotSpan? second)
        {
            First = first;
            Second = second;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public static AspPairState Get(ITextBuffer buffer)
        {
            return buffer.Properties.GetOrCreateSingletonProperty(() => new AspPairState());
        }
    }
}
