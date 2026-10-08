using System;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Diagnostics
{
    // Diagnóstico temporário (Marco 0, item a): grava o content type real dos
    // buffers .asp no VS 2026. Remove após confirmar o tipo.
    [Export(typeof(IWpfTextViewCreationListener))]
    [ContentType("text")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    internal sealed class ContentTypeLogger : IWpfTextViewCreationListener
    {
        public void TextViewCreated(IWpfTextView textView)
        {
            try
            {
                if (!textView.TextBuffer.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument doc))
                    return;
                if (doc.FilePath == null || !doc.FilePath.EndsWith(".asp", StringComparison.OrdinalIgnoreCase))
                    return;
                var ct = textView.TextBuffer.ContentType;
                var bases = string.Join(",", ct.BaseTypes.Select(b => b.TypeName));
                File.AppendAllText(
                    Path.Combine(Path.GetTempPath(), "AspClassicDiag.log"),
                    $"{DateTime.Now:O} path={doc.FilePath} ct={ct.TypeName} display={ct.DisplayName} bases=[{bases}]{Environment.NewLine}");
            }
            catch
            {
                // diagnóstico nunca pode quebrar o editor
            }
        }
    }
}
