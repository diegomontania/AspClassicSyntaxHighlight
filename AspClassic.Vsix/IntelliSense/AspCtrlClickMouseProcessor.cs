using System;
using System.ComponentModel.Composition;
using System.Linq;
using System.Windows.Input;
using AspClassic.Core.Declarations;
using AspClassic.Core.Model;
using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.IntelliSense
{
    // Ctrl+Click navega para a definição da função/sub sob o mouse (Marco 6b).
    // Com Ctrl pressionado, o cursor vira "mão" quando a palavra sob o mouse
    // resolve para uma declaração local; soltar Ctrl volta ao padrão.
    [Export(typeof(IMouseProcessorProvider))]
    [ContentType("WebForms")]
    [Name("AspClassicCtrlClick")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    internal sealed class AspCtrlClickProvider : IMouseProcessorProvider
    {
        public IMouseProcessor GetAssociatedProcessor(IWpfTextView wpfTextView)
        {
            return new Processor(wpfTextView);
        }

        // Keyboard.Modifiers lê o estado CACHEADO do KeyboardDevice, e o cache é
        // atualizado em volta do despacho do evento — dentro do handler da própria
        // tecla de modificação ele não é fonte confiável. O evento é: diz qual
        // tecla mudou (e.Key) e em que sentido (RoutedEvent), sem depender de
        // estado global nenhum. Nas demais teclas o cache serve.
        //
        // Fica no provider (e não no Processor) porque é a única decisão deste
        // arquivo que dá para pinar sem tocar em teclado/mouse REAIS: o teste
        // monta o KeyEventArgs e chama daqui.
        internal static bool CtrlDepoisDoEvento(KeyEventArgs e)
        {
            if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl)
                return e.RoutedEvent == Keyboard.KeyDownEvent;
            return CtrlAgora();
        }

        internal static bool CtrlAgora() =>
            (Keyboard.Modifiers & ModifierKeys.Control) != 0;

        private sealed class Processor : MouseProcessorBase
        {
            private readonly IWpfTextView _view;

            // Delegates em campo, não lambdas anônimos: um lambda não pode ser
            // removido depois, e o handler continuaria disparando sobre o
            // VisualElement de uma view já fechada (V6).
            private readonly KeyEventHandler _aoTeclar;
            private readonly MouseEventHandler _aoSairDoMouse;
            private readonly EventHandler _aoFechar;

            public Processor(IWpfTextView view)
            {
                _view = view;
                _aoTeclar = OnKeyChanged;
                _aoSairDoMouse = (s, e) => ResetCursor();
                _aoFechar = (s, e) => Desassinar();

                _view.VisualElement.KeyDown += _aoTeclar;
                _view.VisualElement.KeyUp += _aoTeclar;
                _view.VisualElement.MouseLeave += _aoSairDoMouse;
                _view.Closed += _aoFechar;
            }

            // Os TRÊS handlers saem: o de MouseLeave e o próprio de Closed
            // ficavam ligados para sempre no VisualElement de uma view morta.
            private void Desassinar()
            {
                _view.VisualElement.KeyDown -= _aoTeclar;
                _view.VisualElement.KeyUp -= _aoTeclar;
                _view.VisualElement.MouseLeave -= _aoSairDoMouse;
                _view.Closed -= _aoFechar;
            }

            private void OnKeyChanged(object sender, KeyEventArgs e)
            {
                // R8: este é o caminho do TECLADO do usuário. Sem a proteção, uma
                // exceção de TryGetPoint/Resolves (o duplo de teste sem
                // TextViewLines é o caso óbvio; no IDE, um grafo de buffers que
                // não mapeia) escapava pelo handler de KeyDown do VisualElement.
                try
                {
                    UpdateCursor(AspCtrlClickProvider.CtrlDepoisDoEvento(e));
                }
                catch
                {
                    // R8: falhar sem quebrar o editor
                }
            }

            public override void PostprocessMouseMove(MouseEventArgs e)
            {
                // R8: falhar sem quebrar o editor.
                try
                {
                    UpdateCursor(AspCtrlClickProvider.CtrlAgora());
                }
                catch
                {
                    // R8: falhar sem quebrar o editor
                }
            }

            public override void PreprocessMouseLeftButtonDown(MouseButtonEventArgs e)
            {
                // R8: falhar sem quebrar o editor.
                try
                {
                    if (!AspCtrlClickProvider.CtrlAgora()) return;
                    if (!TryGetPoint(out var point)) return;
                    Microsoft.VisualStudio.Shell.ThreadHelper.ThrowIfNotOnUIThread();
                    if (AspNavigation.Navigate(_view, point))
                        e.Handled = true; // navegou: não move o caret do clique
                }
                catch
                {
                    // R8: falhar sem quebrar o editor
                }
            }

            private void UpdateCursor(bool ctrl)
            {
                if (!ctrl || !TryGetPoint(out var point) || !Resolves(point))
                {
                    // Cursor nativo do editor (IBeam no texto, seta nas
                    // margens) — não forçar IBeam, o editor sabe a região.
                    _view.VisualElement.Cursor = null;
                    return;
                }
                _view.VisualElement.Cursor = Cursors.Hand;
            }

            private void ResetCursor()
            {
                _view.VisualElement.Cursor = null; // volta ao cursor do editor
            }

            private bool Resolves(SnapshotPoint point)
            {
                if (!AspBufferLocator.TryFind(_view, out var buffer, out var filePath)) return false;
                var mapped = _view.BufferGraph.MapDownToBuffer(
                    point, PointTrackingMode.Negative, buffer, PositionAffinity.Predecessor);
                if (!mapped.HasValue) return false;
                var cache = BufferParseCache.Get(buffer, AspParser.Parse);
                cache.Get(out _, out var text, out var parse);

                // A diretiva responde ANTES da palavra — a mesma precedência
                // do Navigate, para a mão aparecer exatamente onde o clique
                // vai navegar. Diretiva não resolvida não vira mão.
                if (IncludeResolver.IsDirectiveAt(parse.Tokens, mapped.Value.Position))
                {
                    var include = IncludeResolver.DirectiveAt(text, parse, filePath, mapped.Value.Position);
                    return include != null && include.Status == IncludeResolver.IncludeStatus.Resolved;
                }

                var word = AspNavigation.WordAt(text, mapped.Value.Position);
                if (word.Length == 0) return false;
                if (FileDeclarations.CollectWithPositions(parse)
                    .Any(d => d.Name.Equals(word, StringComparison.OrdinalIgnoreCase)))
                    return true;
                return IncludeResolver.Analyze(text, parse, filePath).Files.Any(f => f.Declarations.Any(d =>
                    d.Name.Equals(word, StringComparison.OrdinalIgnoreCase)));
            }

            private bool TryGetPoint(out SnapshotPoint point)
            {
                point = default;
                var y = Mouse.GetPosition(_view.VisualElement).Y + _view.ViewportTop;
                var line = _view.TextViewLines.GetTextViewLineContainingYCoordinate(y);
                if (line == null) return false;
                var x = Mouse.GetPosition(_view.VisualElement).X + _view.ViewportLeft;
                var p = line.GetBufferPositionFromXCoordinate(x, false);
                if (!p.HasValue) return false;
                point = p.Value;
                return true;
            }
        }
    }
}
