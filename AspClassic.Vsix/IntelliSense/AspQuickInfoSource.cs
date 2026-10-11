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
        private System.Collections.Generic.IReadOnlyList<IncludeResolver.IncludedFile> _cachedIncludes;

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
                    _cachedIncludes = path != null
                        ? IncludeResolver.Resolve(text, path)
                        : Array.Empty<IncludeResolver.IncludedFile>();
                }
                var pos = mapped.Value.Position;
                var (word, memberOf, wordStart) = WordAt(text, pos);
                var content = ContentFor(word, memberOf, text);
                if (content == null)
                    return Task.FromResult<QuickInfoItem>(null);

                var bufferSpan = new SnapshotSpan(bufferSnapshot, new Span(wordStart, word.Length));
                var viewSpans = session.TextView.BufferGraph.MapUpToBuffer(
                    bufferSpan, SpanTrackingMode.EdgeInclusive, session.TextView.TextBuffer);
                var applicableTo = viewSpans.Count > 0
                    ? session.TextView.TextSnapshot.CreateTrackingSpan(viewSpans[0].Span, SpanTrackingMode.EdgeInclusive)
                    : session.TextView.TextSnapshot.CreateTrackingSpan(0, 0, SpanTrackingMode.EdgeInclusive);
                return Task.FromResult(new QuickInfoItem(applicableTo, content));
            }
            catch
            {
                return Task.FromResult<QuickInfoItem>(null);
            }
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
            foreach (var file in _cachedIncludes)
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
