using System;
using System.Linq;
using AspClassic.Core.Declarations;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;
using AspClassic.Vsix.Support;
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
                if (!AspBufferLocator.TryFind(view, out var buffer, out var filePath)) return false;

                var mapped = view.BufferGraph.MapDownToBuffer(
                    viewPosition, PointTrackingMode.Negative, buffer, PositionAffinity.Predecessor);
                if (!mapped.HasValue) return false;

                BufferParseCache.Get(buffer, AspParser.Parse).Get(out var snapshot, out var text, out var parse);

                // A diretiva responde ANTES da palavra: o texto dentro do
                // file="..." não é declaração, e clicar nele deve abrir o alvo.
                // Se a diretiva existe mas não resolve (ou é virtual=, que a
                // resolução não cobre), não se tenta interpretar o caminho
                // como nome de função — o hover já explica o motivo.
                if (IncludeResolver.IsDirectiveAt(parse.Tokens, mapped.Value.Position))
                {
                    var include = IncludeResolver.DirectiveAt(text, parse, filePath, mapped.Value.Position);
                    if (include == null || include.Status != IncludeResolver.IncludeStatus.Resolved)
                        return false;
                    return OpenAndMove(include.AttemptedPath, 0);
                }

                var word = WordAt(text, mapped.Value.Position);
                if (word.Length == 0) return false;

                var local = FileDeclarations.CollectWithPositions(parse)
                    .FirstOrDefault(d => d.Name.Equals(word, StringComparison.OrdinalIgnoreCase));
                if (local.Name != null)
                {
                    return MoveTo(view, snapshot, local.Position);
                }

                // Cross-file: primeiro include que declara a palavra. O parse já
                // está na mão (linha acima), então o texto não é parseado de novo.
                foreach (var file in IncludeResolver.Analyze(text, parse, filePath).Files)
                {
                    var decl = file.Declarations.FirstOrDefault(d =>
                        d.Name.Equals(word, StringComparison.OrdinalIgnoreCase));
                    if (decl.Name == null) continue;
                    ThreadHelper.ThrowIfNotOnUIThread();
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
            // Toques de shell/COM/editor exigem a UI thread; os dois callers
            // (menu e ctrl+click) já estão nela. Isto é asserção, não mudança
            // de comportamento.
            Microsoft.VisualStudio.Shell.ThreadHelper.ThrowIfNotOnUIThread();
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
            if (!AspBufferLocator.TryFind(view, out var buffer, out _)) return false;
            var snapshot = buffer.CurrentSnapshot;
            var pos = Math.Min(position, Math.Max(snapshot.Length - 1, 0));
            return MoveTo(view, snapshot, pos);
        }

        internal static string WordAt(string text, int pos)
        {
            var span = WordSpans.At(text, pos);
            return text.Substring(span.Start, span.Length);
        }
    }
}
