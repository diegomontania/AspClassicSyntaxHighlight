using System;
using System.ComponentModel.Composition;
using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.PairHighlight
{
    // Liga o caret da view ao recálculo do par (AspPairCalculator). A lógica de
    // par é pura no Core (PairFinder, testada); aqui só há o ciclo de vida da
    // view. O estado do par vive na propriedade da VIEW, não do buffer: num
    // split há duas views do mesmo .asp com carets independentes, e um estado
    // por buffer faria o par de uma apagar o da outra.
    [Export(typeof(IWpfTextViewCreationListener))]
    [ContentType("any")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    internal sealed class AspPairHighlightController : IWpfTextViewCreationListener
    {
        public void TextViewCreated(IWpfTextView textView)
        {
            try
            {
                if (!AspBufferLocator.TryFind(textView, out _, out _)) return;

                // Um observador por view. O listener do MEF é uma instância só
                // para todas as views, então guardar a view num campo dele faria
                // a última view criada sobrescrever as anteriores; e o observador
                // precisa das suas próprias referências para poder desassinar.
                new ViewWatcher(textView);
            }
            catch
            {
                // R8: falhar sem quebrar o editor
            }
        }

        // Mantido vivo pelas assinaturas que faz na view; ele mesmo as desfaz
        // no Closed. Métodos nomeados (e não lambdas anônimos) porque um lambda
        // não pode ser removido depois: o handler continuaria rodando sobre uma
        // view já fechada.
        private sealed class ViewWatcher
        {
            private readonly IWpfTextView _view;

            internal ViewWatcher(IWpfTextView view)
            {
                _view = view;
                view.Caret.PositionChanged += OnCaretMoved;
                view.Closed += OnViewClosed;
                AspPairCalculator.Update(view);
            }

            private void OnCaretMoved(object sender, CaretPositionChangedEventArgs e)
            {
                AspPairCalculator.Update(_view);
            }

            private void OnViewClosed(object sender, EventArgs e)
            {
                _view.Caret.PositionChanged -= OnCaretMoved;
                _view.Closed -= OnViewClosed;
            }
        }
    }
}
