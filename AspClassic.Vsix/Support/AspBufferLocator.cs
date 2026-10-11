using System;
using System.Diagnostics;
using System.IO;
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

        // Sonda do V7 (ver comentário em TryFind): quantas buscas acharam MAIS
        // DE UM .asp de disco na mesma view — isto é, quantas vezes a premissa
        // do compare ("os dois lados no mesmo BufferGraph") se confirmou — e,
        // dessas, quantas o caret não conseguiu desempatar.
        internal static int Ambiguidades => _ambiguidades;
        internal static int NaoResolvidasPeloCaret => _naoResolvidas;

        // Rastro da medida do V7. Trace.* sai para o OutputDebugString, que só
        // aparece com depurador anexado — e a medida é feita abrindo um compare
        // no IDE, sem depurador. Sem este arquivo, "nada no Output" seria lido
        // como "V7 não existe" (falso negativo) em vez de "não instrumentado".
        //
        // Instrumento TEMPORÁRIO, do tamanho do item: o arquivo nasce na
        // primeira busca de cada sessão do VS (sinal de vida), só ganha linha
        // nova no caso ambíguo e para depois do teto. Sai quando o V7 fechar.
        internal static readonly string CaminhoDoRastro =
            Path.Combine(Path.GetTempPath(), "aspclassic-v7.log");

        private const int TetoDeLinhasDoRastro = 200;
        private static readonly object _travaDoRastro = new object();
        private static int _linhasDoRastro;

        // Quem lê o rastro é uma pessoa, no Notepad ou no Get-Content: sem BOM,
        // o PowerShell 5.1 (ANSI por padrão) mostra os acentos quebrados e o
        // instrumento parece defeituoso justo na hora da medida.
        private static readonly System.Text.UTF8Encoding _utf8ComBom = new System.Text.UTF8Encoding(true);

        // Buffer de disco + caminho do arquivo, ou false quando a view não
        // hospeda um documento .asp (ex.: arquivo solto em outro content type).
        internal static bool TryFind(ITextView view, out ITextBuffer buffer, out string filePath)
        {
            buffer = null;
            filePath = null;
            if (view == null) return false;
            // Fora do try do rastro de propósito: GarantirRastro já engole tudo,
            // e ela é justamente quem dá o sinal de vida da medida.
            GarantirRastro();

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
                // de antes e deixa o rastro — é este o caso que a medida no IDE
                // precisa distinguir.
                _naoResolvidas++;
                Registrar(
                    "dois buffers .asp de disco na mesma view ('" + primeiroCaminho +
                    "' e '" + segundoCaminho + "') e o caret não desempatou; escolhido o primeiro. " +
                    "Se isto for um compare, V7 é real e a escolha precisa de outro critério.");
                buffer = primeiro;
                filePath = primeiroCaminho;
                return true;
            }

            bool ehPrimeiro = ReferenceEquals(escolhido, primeiro);
            Registrar(
                "dois .asp de disco na mesma view ('" + primeiroCaminho + "' e '" +
                segundoCaminho + "'); o caret alcança " + (ehPrimeiro ? primeiroCaminho : segundoCaminho) + ".");
            buffer = escolhido;
            filePath = ehPrimeiro ? primeiroCaminho : segundoCaminho;
            return true;
        }

        // O arquivo nasce na PRIMEIRA busca de cada sessão do VS, com uma linha
        // de apresentação. Sem isso, "arquivo não existe" seria ambíguo entre
        // "V7 é falso" e "a extensão nem rodou" — e a medida não pode ter essa
        // dúvida. Arquivo com a apresentação e sem linha de ambiguidade = sinal
        // positivo de que os dois lados de um compare NÃO caem no mesmo grafo.
        private static void GarantirRastro()
        {
            lock (_travaDoRastro)
            {
                if (_linhasDoRastro > 0) return;
                _linhasDoRastro = 1;
                try
                {
                    File.WriteAllText(
                        CaminhoDoRastro,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") +
                        " AspBufferLocator ativo (medida do V7)." + Environment.NewLine +
                        "Linha de ambiguidade abaixo = dois .asp de disco no MESMO BufferGraph " +
                        "(a premissa do compare se confirmou)." + Environment.NewLine +
                        "Só esta apresentação = a premissa NÃO se confirmou." + Environment.NewLine,
                        _utf8ComBom);
                }
                catch
                {
                    // R8: instrumento de medida nunca quebra o editor.
                }
            }
        }

        private static void Registrar(string mensagem)
        {
            Trace.TraceWarning(mensagem);
            try
            {
                lock (_travaDoRastro)
                {
                    if (_linhasDoRastro++ >= TetoDeLinhasDoRastro) return;
                    File.AppendAllText(
                        CaminhoDoRastro,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + mensagem + Environment.NewLine,
                        _utf8ComBom);
                }
            }
            catch
            {
                // R8: instrumento de medida nunca quebra o editor.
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
