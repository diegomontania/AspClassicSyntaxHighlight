using System;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.PairHighlight
{
    // Estado do par: o controller escreve, o tagger lê. Evita import MEF de
    // classe internal (composição falha sem export do contrato).
    //
    // Chaveado pela PropertyCollection do DONO do estado, e o dono é a VIEW,
    // não o buffer: num split (ou view + Peek) há duas views sobre o mesmo
    // .asp com carets independentes, e um estado por buffer faria o par de uma
    // view ser sobrescrito pelo da outra.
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

        public static AspPairState Get(PropertyCollection properties)
        {
            return properties.GetOrCreateSingletonProperty(() => new AspPairState());
        }
    }
}
