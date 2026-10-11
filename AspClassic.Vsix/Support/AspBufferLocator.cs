using System;
using System.Diagnostics;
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

        private static int _ambiguidades;

        // Quantas vezes a varredura achou mais de um buffer .asp de disco na
        // mesma view. Zero em uso normal; o teste usa para provar que a sonda
        // dispara quando (e só quando) há ambiguidade.
        internal static int Ambiguidades => _ambiguidades;

        // Buffer de disco + caminho do arquivo, ou false quando a view não
        // hospeda um documento .asp (ex.: arquivo solto em outro content type).
        internal static bool TryFind(ITextView view, out ITextBuffer buffer, out string filePath)
        {
            buffer = null;
            filePath = null;
            if (view == null) return false;

            // V7 — EM ABERTO: num compare/diff os DOIS lados podem cair no mesmo
            // BufferGraph, e esta varredura devolve o primeiro .asp na ordem de
            // enumeração — que seria o lado errado em metade dos casos. A
            // premissa (os dois lados no mesmo grafo) NUNCA foi medida, então a
            // escolha continua a mesma de antes; o que muda é que a ambiguidade
            // deixa de ser silenciosa. O rastro abaixo é a sonda: abrir um
            // compare de dois .asp e ler o Output do VS diz se a premissa vale.
            // NÃO trocar a escolha por heurística antes dessa medida.
            ITextBuffer segundo = null;
            string segundoCaminho = null;
            foreach (var b in view.BufferGraph.GetTextBuffers(_ => true))
            {
                if (b.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument doc)
                    && doc.FilePath != null
                    && doc.FilePath.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                {
                    if (buffer == null)
                    {
                        buffer = b;
                        filePath = doc.FilePath;
                        continue;
                    }
                    segundo = b;
                    segundoCaminho = doc.FilePath;
                    break;
                }
            }

            if (segundo != null)
            {
                _ambiguidades++;
                Trace.TraceWarning(
                    "AspBufferLocator: dois buffers .asp de disco na mesma view ('" + filePath +
                    "' e '" + segundoCaminho + "'); a varredura escolheu o primeiro. " +
                    "Se isto for um compare, V7 é real e a escolha precisa desempatar.");
            }

            return buffer != null;
        }
    }
}
