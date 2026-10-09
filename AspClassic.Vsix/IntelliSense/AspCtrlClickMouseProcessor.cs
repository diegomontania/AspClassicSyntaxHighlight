using System;
using System.ComponentModel.Composition;
using System.Linq;
using System.Windows.Input;
using AspClassic.Core.Declarations;
using AspClassic.Core.Model;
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

        private sealed class Processor : MouseProcessorBase
        {
            private readonly IWpfTextView _view;
            private ITextSnapshot _cachedSnapshot;
            private ParseResult _cachedParse;
            private System.Collections.Generic.IReadOnlyList<IncludeResolver.IncludedFile> _cachedIncludes;

            public Processor(IWpfTextView view)
            {
                _view = view;
                _view.VisualElement.KeyDown += OnKeyChanged;
                _view.VisualElement.KeyUp += OnKeyChanged;
                _view.VisualElement.MouseLeave += (s, e) => ResetCursor();
                _view.Closed += (s, e) =>
                {
                    _view.VisualElement.KeyDown -= OnKeyChanged;
                    _view.VisualElement.KeyUp -= OnKeyChanged;
                };
            }

            private void OnKeyChanged(object sender, KeyEventArgs e)
            {
                UpdateCursor();
            }

            public override void PostprocessMouseMove(MouseEventArgs e)
            {
                // R8: falhar sem quebrar o editor.
                try
                {
                    UpdateCursor();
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
                    if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
                    if (!TryGetPoint(out var point)) return;
                    if (AspNavigation.Navigate(_view, point))
                        e.Handled = true; // navegou: não move o caret do clique
                }
                catch
                {
                    // R8: falhar sem quebrar o editor
                }
            }

            private void UpdateCursor()
            {
                var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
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
                if (!AspNavigation.FindBuffer(_view, out var buffer, out var filePath)) return false;
                var mapped = _view.BufferGraph.MapDownToBuffer(
                    point, PointTrackingMode.Negative, buffer, PositionAffinity.Predecessor);
                if (!mapped.HasValue) return false;
                var snapshot = buffer.CurrentSnapshot;
                if (_cachedSnapshot != snapshot)
                {
                    _cachedSnapshot = snapshot;
                    _cachedParse = AspParser.Parse(snapshot.GetText());
                    _cachedIncludes = IncludeResolver.Resolve(snapshot.GetText(), filePath);
                }
                var word = AspNavigation.WordAt(snapshot.GetText(), mapped.Value.Position);
                if (word.Length == 0) return false;
                if (FileDeclarations.CollectWithPositions(_cachedParse)
                    .Any(d => d.Name.Equals(word, StringComparison.OrdinalIgnoreCase)))
                    return true;
                return _cachedIncludes.Any(f => f.Declarations.Any(d =>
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
