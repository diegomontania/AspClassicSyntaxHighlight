using System;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AspClassic.Core.Declarations;
using AspClassic.Core.Definitions;
using AspClassic.Core.Model;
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
        private ITextSnapshot _cachedSnapshot;
        private ParseResult _cachedParse;
        private System.Collections.Generic.IReadOnlyList<IncludeResolver.IncludedFile> _cachedIncludes;

        public AspQuickInfoSource(ITextBuffer buffer)
        {
            _buffer = buffer;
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

                var bufferSnapshot = _buffer.CurrentSnapshot;
                if (_cachedSnapshot != bufferSnapshot)
                {
                    _cachedSnapshot = bufferSnapshot;
                    _cachedParse = AspParser.Parse(bufferSnapshot.GetText());
                    string path = null;
                    if (_buffer.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument doc))
                        path = doc.FilePath;
                    _cachedIncludes = path != null
                        ? IncludeResolver.Resolve(bufferSnapshot.GetText(), path)
                        : Array.Empty<IncludeResolver.IncludedFile>();
                }

                var text = bufferSnapshot.GetText();
                var pos = mapped.Value.Position;
                var (word, memberOf) = WordAt(text, pos);
                var content = ContentFor(word, memberOf, text);
                if (content == null)
                    return Task.FromResult<QuickInfoItem>(null);

                var bufferSpan = new SnapshotSpan(bufferSnapshot, new Span(pos - word.Length, word.Length));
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

        internal static (string word, string memberOf) WordAt(string text, int pos)
        {
            int start = pos;
            while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] == '_')) start--;
            int end = pos;
            while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '_')) end++;
            var word = text.Substring(start, end - start);
            if (start >= 2 && text[start - 1] == '.')
            {
                int j = start - 2;
                while (j > 0 && (char.IsLetterOrDigit(text[j - 1]) || text[j - 1] == '_')) j--;
                return (word, text.Substring(j, start - 1 - j));
            }
            return (word, null);
        }

        public void Dispose() { }
    }
}
