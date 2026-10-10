using System;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;

namespace AspClassic.Vsix.Support
{
    // Localiza o buffer de disco do documento .asp de uma view. Estava
    // triplicado (navegação, par highlighting, guardião do outlining) com a
    // mesma varredura do BufferGraph e o mesmo teste de extensão.
    internal static class AspBufferLocator
    {
        internal const string Extension = ".asp";

        // Buffer de disco + caminho do arquivo, ou false quando a view não
        // hospeda um documento .asp (ex.: arquivo solto em outro content type).
        internal static bool TryFind(IWpfTextView view, out ITextBuffer buffer, out string filePath)
        {
            buffer = null;
            filePath = null;
            if (view == null) return false;
            foreach (var b in view.BufferGraph.GetTextBuffers(_ => true))
            {
                if (b.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument doc)
                    && doc.FilePath != null
                    && doc.FilePath.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                {
                    buffer = b;
                    filePath = doc.FilePath;
                    return true;
                }
            }
            return false;
        }
    }
}
