using System;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AspClassic.Core.Declarations;
using AspClassic.Core.Definitions;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;
using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Language.Intellisense;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.IntelliSense
{
    // Hover (Marco 6): palavra sob o cursor -> assinatura + resumo das
    // definições; função local mostra a linha de definição; função de outro
    // arquivo (include) mostra onde está e o atalho de navegação.
    //
    // Marco 7: o cursor sobre <!--#include--> responde pelo include — resolveu
    // (para onde, quantas definições) ou não resolveu (e por quê). Aviso é
    // hover, não squiggle: no legado medido 185 de 193 diretivas não resolvem,
    // e marcar todas encheria a tela de vermelho por um dado que só o servidor
    // tem.
    [Export(typeof(IAsyncQuickInfoSourceProvider))]
    [ContentType("WebForms")]
    [Name("AspClassicQuickInfo")]
    internal sealed class AspQuickInfoSourceProvider : IAsyncQuickInfoSourceProvider
    {
        public IAsyncQuickInfoSource TryCreateQuickInfoSource(ITextBuffer textBuffer)
        {
            return new AspQuickInfoSource(textBuffer);
        }
    }

    internal sealed class AspQuickInfoSource : IAsyncQuickInfoSource
    {
        private readonly ITextBuffer _buffer;
        private readonly BufferParseCache _cache;
        private ITextSnapshot _cachedSnapshot;
        private ParseResult _cachedParse;
        // UMA análise, não duas: antes eram _cachedIncludes + _cachedDiagnostics,
        // e a coerência entre os dois dependia de serem recalculados no mesmo if.
        private IncludeResolver.AnalyzeResult _cachedAnalysis;

        public AspQuickInfoSource(ITextBuffer buffer)
        {
            _buffer = buffer;
            _cache = BufferParseCache.Get(buffer, AspParser.Parse);
        }

        public Task<QuickInfoItem> GetQuickInfoItemAsync(
            IAsyncQuickInfoSession session, CancellationToken cancellationToken)
        {
            // R8: falhar sem quebrar o editor.
            try
            {
                var snapshot = session.TextView.TextSnapshot;
                var trigger = session.GetTriggerPoint(snapshot);
                if (!trigger.HasValue)
                    return Task.FromResult<QuickInfoItem>(null);

                // Posição da view (projeção) mapeada para o buffer de disco.
                var mapped = session.TextView.BufferGraph.MapDownToBuffer(
                    trigger.Value, PointTrackingMode.Negative, _buffer, PositionAffinity.Predecessor);
                if (!mapped.HasValue)
                    return Task.FromResult<QuickInfoItem>(null);

                _cache.Get(out var bufferSnapshot, out var text, out _cachedParse);
                if (!ReferenceEquals(_cachedSnapshot, bufferSnapshot))
                {
                    _cachedSnapshot = bufferSnapshot;
                    string path = null;
                    if (_buffer.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument doc))
                        path = doc.FilePath;
                    // O parse deste snapshot já está em _cachedParse: passá-lo faz
                    // o texto hospedeiro ser parseado zero vezes lá dentro.
                    _cachedAnalysis = path != null
                        ? IncludeResolver.Analyze(text, _cachedParse, path)
                        : IncludeResolver.AnalyzeResult.Empty;
                }
                var pos = mapped.Value.Position;

                // A diretiva responde ANTES da palavra: o texto dentro do
                // file="..." não é palavra de código e cairia no hover mudo.
                var diretiva = IncludeAt(_cachedAnalysis.Directives, pos);
                if (diretiva != null)
                    return Task.FromResult(new QuickInfoItem(
                        ApplicableTo(session, new SnapshotSpan(
                            bufferSnapshot, new Span(diretiva.Start, diretiva.Length))),
                        FormatInclude(diretiva)));

                var (word, memberOf, wordStart) = WordAt(text, pos);
                var content = ContentFor(word, memberOf, text);
                if (content == null)
                    return Task.FromResult<QuickInfoItem>(null);

                return Task.FromResult(new QuickInfoItem(
                    ApplicableTo(session, new SnapshotSpan(bufferSnapshot, new Span(wordStart, word.Length))),
                    content));
            }
            catch
            {
                return Task.FromResult<QuickInfoItem>(null);
            }
        }

        // O Span tem de subir para a view (o diff usa projeção); sem projeção
        // correspondente, cai num span vazio — o QuickInfo aparece, só não
        // fica ancorado na palavra.
        private static ITrackingSpan ApplicableTo(IAsyncQuickInfoSession session, SnapshotSpan bufferSpan)
        {
            var viewSpans = session.TextView.BufferGraph.MapUpToBuffer(
                bufferSpan, SpanTrackingMode.EdgeInclusive, session.TextView.TextBuffer);
            return viewSpans.Count > 0
                ? session.TextView.TextSnapshot.CreateTrackingSpan(viewSpans[0].Span, SpanTrackingMode.EdgeInclusive)
                : session.TextView.TextSnapshot.CreateTrackingSpan(0, 0, SpanTrackingMode.EdgeInclusive);
        }

        // A diretiva sob o caret. A regra do span vive no Core (IncludeResolver)
        // porque a navegação também precisa dela: o hover e o Ctrl+Click não
        // podem discordar sobre onde a diretiva começa e termina.
        internal static IncludeResolver.IncludeDiagnostic IncludeAt(
            System.Collections.Generic.IReadOnlyList<IncludeResolver.IncludeDiagnostic> diretivas, int pos)
        {
            return IncludeResolver.DirectiveAt(diretivas, pos);
        }

        // O texto do hover. O caminho tentado é o que o usuário precisa ver
        // quando falha: é ele que mostra onde a extensão procurou, e a
        // diferença para onde o arquivo está de verdade.
        internal static string FormatInclude(IncludeResolver.IncludeDiagnostic d)
        {
            var nl = Environment.NewLine;
            // Sem braço "default" DE PROPÓSITO, e com o aviso de "valor sem nome"
            // desligado no escopo mais estreito possível: os seis membros estão
            // todos aqui, e um status NOVO passa a dar CS8509 — que segue ligado,
            // e a rotina de verificação exige 0 warnings — em vez de cair calado
            // numa mensagem errada. Valor sem nome não existe em produção: quem
            // constrói o diagnóstico é o Diagnose.
#pragma warning disable CS8524
            return d.Status switch
            {
                IncludeResolver.IncludeStatus.Resolved =>
                    "Include: " + d.AttemptedPath + nl + Definicoes(d.DeclarationCount) + nl + AtalhoParaAbrir,
                IncludeResolver.IncludeStatus.NotFound =>
                    "Include não encontrado: " + d.AttemptedPath + nl + RegraDoCaminho,
                IncludeResolver.IncludeStatus.Rooted =>
                    "Include ignorado: caminho absoluto (" + d.IncludePath + ")" + nl + RegraDoCaminho,
                IncludeResolver.IncludeStatus.TooLarge =>
                    "Include ignorado: passa de 1 MB (" + Alvo(d) + ")",
                IncludeResolver.IncludeStatus.Unreadable =>
                    "Include ilegível: " + Alvo(d),
                IncludeResolver.IncludeStatus.InvalidPath =>
                    "Include com caminho inválido: " + d.IncludePath,
            };
#pragma warning restore CS8524
        }

        private const string RegraDoCaminho =
            "file= é relativo à pasta deste arquivo (no IIS, caminho absoluto é virtual=).";

        // O hover é onde o usuário descobre o Ctrl+Click: o caminho do include
        // não parece clicável. Só aparece quando resolve — não se promete
        // navegação para um alvo que não existe.
        private const string AtalhoParaAbrir = "Ctrl+Click abre o arquivo incluído.";

        private static string Alvo(IncludeResolver.IncludeDiagnostic d) => d.AttemptedPath ?? d.IncludePath;

        private static string Definicoes(int total)
        {
            if (total == 0) return "Nenhuma definição neste arquivo nem nos que ele inclui.";
            return total == 1 ? "1 definição" : total + " definições";
        }

        private string ContentFor(string word, string memberOf, string text)
        {
            if (memberOf != null)
            {
                var member = AspDefinitions.MembersOf(memberOf)
                    .FirstOrDefault(m => m.Name.Equals(word, StringComparison.OrdinalIgnoreCase));
                return member != null ? Format(member.Signature ?? member.Name, member.Summary) : null;
            }

            var global = AspDefinitions.Find(word);
            if (global != null) return Format(global.Signature ?? global.Name, global.Summary);
            if (AspDefinitions.Keywords.TryGetValue(word, out var kwDoc) && !string.IsNullOrEmpty(kwDoc))
                return word + Environment.NewLine + kwDoc;

            // Função/sub local: mostra a linha de definição.
            var local = FileDeclarations.CollectWithPositions(_cachedParse)
                .FirstOrDefault(d => d.Name.Equals(word, StringComparison.OrdinalIgnoreCase));
            if (local.Name != null)
            {
                var line = DefinitionLine(text, local.Position);
                return line ?? word;
            }

            // Função/sub de outro arquivo (include): avisa onde está e como ir.
            foreach (var file in _cachedAnalysis.Files)
            {
                var decl = file.Declarations.FirstOrDefault(d =>
                    d.Name.Equals(word, StringComparison.OrdinalIgnoreCase));
                if (decl.Name == null) continue;
                return $"Definida em: {Path.GetFileName(file.Path)}" +
                       Environment.NewLine +
                       "Ctrl+Clique abre o arquivo e vai até a definição.";
            }
            return null;
        }

        private static string DefinitionLine(string text, int position)
        {
            var start = text.LastIndexOf('\n', Math.Max(position - 1, 0)) + 1;
            var end = text.IndexOf('\n', position);
            if (end < 0) end = text.Length;
            var line = text.Substring(start, end - start).Trim();
            return line.Length > 0 ? line : null;
        }

        private static string Format(string signature, string summary)
        {
            if (string.IsNullOrEmpty(summary)) return signature;
            return signature + Environment.NewLine + Environment.NewLine + summary;
        }

        // O start tem de sair daqui junto com a palavra: WordSpans.At devolve o
        // identificador INTEIRO que contem pos (recua e avanca), entao derivar o
        // inicio com "pos - word.Length" so vale com o cursor no fim da palavra.
        // No meio dela o Span sairia com Start negativo (ArgumentOutOfRange).
        internal static (string word, string memberOf, int start) WordAt(string text, int pos)
        {
            var span = WordSpans.At(text, pos);
            return (text.Substring(span.Start, span.Length), span.Owner, span.Start);
        }

        public void Dispose() { }
    }
}
