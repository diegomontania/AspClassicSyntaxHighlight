using System;
using System.Linq;
using AspClassic.Core.Declarations;
using AspClassic.Core.Model;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;

namespace AspClassic.Vsix.IntelliSense
{
    // Navegação para definição (Marco 6b/7-lite): dada uma posição na view,
    // acha a palavra, resolve nas declarações do arquivo e — se não achar —
    // nos <!--#include file="...">, abre o arquivo e move o caret. Usada pelo
    // comando Ctrl+Shift+F12 e pelo Ctrl+Click.
    internal static class AspNavigation
    {
        public static bool Navigate(IWpfTextView view, SnapshotPoint viewPosition)
        {
            // R8: falhar sem quebrar o editor.
            try
            {
                if (!FindBuffer(view, out var buffer, out var filePath)) return false;

                var mapped = view.BufferGraph.MapDownToBuffer(
                    viewPosition, PointTrackingMode.Negative, buffer, PositionAffinity.Predecessor);
                if (!mapped.HasValue) return false;

                var snapshot = buffer.CurrentSnapshot;
                var text = snapshot.GetText();
                var word = WordAt(text, mapped.Value.Position);
                if (word.Length == 0) return false;

                var local = FileDeclarations.CollectWithPositions(AspParser.Parse(text))
                    .FirstOrDefault(d => d.Name.Equals(word, StringComparison.OrdinalIgnoreCase));
                if (local.Name != null)
                {
                    return MoveTo(view, snapshot, local.Position);
                }

                // Cross-file: primeiro include que declara a palavra.
                foreach (var file in IncludeResolver.Resolve(text, filePath))
                {
                    var decl = file.Declarations.FirstOrDefault(d =>
                        d.Name.Equals(word, StringComparison.OrdinalIgnoreCase));
                    if (decl.Name == null) continue;
                    return OpenAndMove(file.Path, decl.Position);
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        // Navegação para uma posição do buffer de disco, via mapping da view.
        internal static bool MoveTo(IWpfTextView view, ITextSnapshot snapshot, int position)
        {
            var bufferPoint = new SnapshotPoint(snapshot, position);
            var viewPoint = view.BufferGraph.MapUpToBuffer(
                bufferPoint, PointTrackingMode.Positive, PositionAffinity.Successor, view.TextBuffer);
            if (!viewPoint.HasValue) return false;
            view.Caret.MoveTo(viewPoint.Value);
            view.ViewScroller.EnsureSpanVisible(
                new SnapshotSpan(view.TextSnapshot, viewPoint.Value.Position, 0));
            return true;
        }

        // Abre o documento (ou ativa se já aberto) e move o caret.
        private static bool OpenAndMove(string path, int position)
        {
            Microsoft.VisualStudio.Shell.VsShellUtilities.OpenDocument(
                ServiceProvider.GlobalProvider, path, Guid.Empty,
                out _, out _, out var frame);
            if (frame == null) return false;
            frame.Show();
            var vsTextView = Microsoft.VisualStudio.Shell.VsShellUtilities.GetTextView(frame);
            if (vsTextView == null) return false;
            var cm = ServiceProvider.GlobalProvider.GetService(typeof(SComponentModel)) as IComponentModel;
            var adapter = cm?.DefaultExportProvider.GetExportedValue<IVsEditorAdaptersFactoryService>();
            var view = adapter?.GetWpfTextView(vsTextView);
            if (view == null) return false;
            if (!FindBuffer(view, out var buffer, out _)) return false;
            var snapshot = buffer.CurrentSnapshot;
            var pos = Math.Min(position, Math.Max(snapshot.Length - 1, 0));
            return MoveTo(view, snapshot, pos);
        }

        // Buffer de disco do documento .asp da view + caminho do arquivo.
        internal static bool FindBuffer(IWpfTextView view, out ITextBuffer buffer, out string filePath)
        {
            buffer = null;
            filePath = null;
            foreach (var b in view.BufferGraph.GetTextBuffers(_ => true))
            {
                if (b.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument doc)
                    && doc.FilePath != null
                    && doc.FilePath.EndsWith(".asp", StringComparison.OrdinalIgnoreCase))
                {
                    buffer = b;
                    filePath = doc.FilePath;
                    return true;
                }
            }
            return false;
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
