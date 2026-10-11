using System;
using System.Diagnostics;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Projection;

namespace AspClassic.Vsix.Support
{
    // Localiza o buffer de disco do documento .asp de uma view. Estava
    // triplicado (navegação, par highlighting, guardião do outlining) com a
    // mesma varredura do BufferGraph e o mesmo teste de extensão.
    internal static class AspBufferLocator
    {
        internal const string Extension = ".asp";

        private static int _ambiguidades;
        private static int _naoResolvidas;

        // Quantas buscas acharam MAIS DE UM .asp de disco na mesma view — o caso
        // do compare, que a medida no IDE confirmou (2026-10-11: no modo inline
        // do diff os dois lados caem no mesmo BufferGraph) — e, dessas, quantas
        // o caret não conseguiu desempatar. Sem I/O e sem rastro: são a âncora
        // dos testes, que distinguem "passou pelo ramo ambíguo" de "nem entrou
        // nele".
        internal static int Ambiguidades => _ambiguidades;
        internal static int NaoResolvidasPeloCaret => _naoResolvidas;

        // Buffer de disco + caminho do arquivo, ou false quando a view não
        // hospeda um documento .asp (ex.: arquivo solto em outro content type).
        internal static bool TryFind(ITextView view, out ITextBuffer buffer, out string filePath)
        {
            buffer = null;
            filePath = null;
            if (view == null) return false;

            // V7 — dois .asp de disco na MESMA view acontecem quando o mesmo
            // arquivo aparece duas vezes? Não: acontece num compare/diff, onde
            // os dois lados podem viver no mesmo BufferGraph. A varredura não
            // pode escolher o lado no chute (o lado errado é o par destacado
            // apagando na view em que se está digitando), então ela desempata
            // pelo único critério que os consumidores também usam.
            ITextBuffer primeiro = null;
            string primeiroCaminho = null;
            ITextBuffer segundo = null;
            string segundoCaminho = null;

            foreach (var b in view.BufferGraph.GetTextBuffers(_ => true))
            {
                if (!TryAspDeDisco(b, out var caminho)) continue;
                if (primeiro == null)
                {
                    primeiro = b;
                    primeiroCaminho = caminho;
                    continue;
                }
                segundo = b;
                segundoCaminho = caminho;
                break;
            }

            if (segundo == null)
            {
                buffer = primeiro;
                filePath = primeiroCaminho;
                return primeiro != null;
            }

            _ambiguidades++;
            var escolhido = EscolherPeloCaret(view, primeiro, segundo);
            if (escolhido == null)
            {
                // Nem um nem outro (ou os dois): sem critério, mantém a escolha
                // de antes e deixa o rastro no Trace — é degradação silenciosa,
                // e o Trace (com depurador anexado) é o mínimo para ela não ser
                // invisível.
                _naoResolvidas++;
                Rastrear(
                    "dois buffers .asp de disco na mesma view ('" + primeiroCaminho +
                    "' e '" + segundoCaminho + "') e o caret não desempatou; escolhido o primeiro.");
                buffer = primeiro;
                filePath = primeiroCaminho;
                return true;
            }

            bool ehPrimeiro = ReferenceEquals(escolhido, primeiro);
            Rastrear(
                "dois .asp de disco na mesma view ('" + primeiroCaminho + "' e '" +
                segundoCaminho + "'); o caret alcança " + (ehPrimeiro ? primeiroCaminho : segundoCaminho) + ".");
            buffer = escolhido;
            filePath = ehPrimeiro ? primeiroCaminho : segundoCaminho;
            return true;
        }

        // Rastro do caso ambíguo. Não é instrumento de medida: o arquivo em
        // %TEMP% era a sonda do V7 (o Trace só sai com depurador anexado, e a
        // medida era feita sem ele) e saiu quando o item fechou, em 2026-10-11.
        private static void Rastrear(string mensagem)
        {
            try
            {
                Trace.TraceWarning(mensagem);
            }
            catch
            {
                // R8: rastro nunca quebra o editor
            }
        }

        // O desempate NÃO é heurística: é exatamente a operação que os três
        // consumidores fazem logo depois de escolher o buffer — mapear o caret
        // da view para baixo até ele. Escolher o candidato que o caret alcança
        // é escolher o que eles vão conseguir usar; escolher o outro deixaria o
        // par sem destaque e a navegação sem destino, em silêncio.
        private static ITextBuffer EscolherPeloCaret(ITextView view, ITextBuffer a, ITextBuffer b)
        {
            try
            {
                var caret = view.Caret;
                if (caret == null) return null;
                var ponto = caret.Position.BufferPosition;
                if (ponto.Snapshot == null) return null;

                bool alcancaA = Alcanca(view, ponto, a);
                bool alcancaB = Alcanca(view, ponto, b);
                // Ambíguo de verdade (nenhum ou os dois): não dá para decidir.
                if (alcancaA == alcancaB) return null;
                return alcancaA ? a : b;
            }
            catch
            {
                // R8: a busca nunca quebra o editor; sem desempate, a escolha
                // antiga continua valendo.
                return null;
            }
        }

        private static bool Alcanca(ITextView view, SnapshotPoint ponto, ITextBuffer destino)
        {
            return view.BufferGraph
                .MapDownToBuffer(ponto, PointTrackingMode.Negative, destino, PositionAffinity.Predecessor)
                .HasValue;
        }

        private static bool TryAspDeDisco(ITextBuffer buffer, out string filePath)
        {
            filePath = null;
            if (!buffer.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument doc)) return false;
            if (doc.FilePath == null) return false;
            if (!doc.FilePath.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) return false;
            filePath = doc.FilePath;
            return true;
        }
    }
}
