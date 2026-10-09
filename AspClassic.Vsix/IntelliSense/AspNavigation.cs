using System;
using System.Linq;
using AspClassic.Core.Declarations;
using AspClassic.Core.Model;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;

namespace AspClassic.Vsix.IntelliSense
{
    // Navegação para definição (Marco 6b): dada uma posição na view, acha a
    // palavra, resolve nas declarações do arquivo e move o caret. Usada pelo
    // comando Ctrl+Shift+F12 e pelo Ctrl+Click.
    internal static class AspNavigation
    {
        public static bool Navigate(IWpfTextView view, SnapshotPoint viewPosition)
        {
            // R8: falhar sem quebrar o editor.
            try
            {
                ITextBuffer buffer = null;
                foreach (var b in view.BufferGraph.GetTextBuffers(_ => true))
                {
                    if (b.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument doc)
                        && doc.FilePath != null
                        && doc.FilePath.EndsWith(".asp", StringComparison.OrdinalIgnoreCase))
                    { buffer = b; break; }
                }
                if (buffer == null) return false;

                var mapped = view.BufferGraph.MapDownToBuffer(
                    viewPosition, PointTrackingMode.Negative, buffer, PositionAffinity.Predecessor);
                if (!mapped.HasValue) return false;

                var snapshot = buffer.CurrentSnapshot;
                var text = snapshot.GetText();
                var word = WordAt(text, mapped.Value.Position);
                if (word.Length == 0) return false;

                var target = FileDeclarations.CollectWithPositions(AspParser.Parse(text))
                    .FirstOrDefault(d => d.Name.Equals(word, StringComparison.OrdinalIgnoreCase));
                if (target.Name == null) return false;

                var bufferPoint = new SnapshotPoint(snapshot, target.Position);
                var viewPoint = view.BufferGraph.MapUpToBuffer(
                    bufferPoint, PointTrackingMode.Positive, PositionAffinity.Successor, view.TextBuffer);
                if (!viewPoint.HasValue) return false;
                view.Caret.MoveTo(viewPoint.Value);
                view.ViewScroller.EnsureSpanVisible(
                    new SnapshotSpan(view.TextSnapshot, viewPoint.Value.Position, 0));
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static string WordAt(string text, int pos)
        {
            int start = pos;
            while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] == '_')) start--;
            int end = pos;
            while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '_')) end++;
            return text.Substring(start, end - start);
        }
    }
}
