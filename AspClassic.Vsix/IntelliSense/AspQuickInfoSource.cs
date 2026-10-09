using System;
using System.ComponentModel.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AspClassic.Core.Definitions;
using Microsoft.VisualStudio.Language.Intellisense;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.IntelliSense
{
    // Hover (Marco 6): palavra sob o cursor -> assinatura + resumo das
    // definições (global, keyword ou membro de objeto conhecido).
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
                var text = bufferSnapshot.GetText();
                var pos = mapped.Value.Position;

                var (word, memberOf) = WordAt(text, pos);
                string content = null;
                if (memberOf != null)
                {
                    var member = AspDefinitions.MembersOf(memberOf)
                        .FirstOrDefault(m => m.Name.Equals(word, StringComparison.OrdinalIgnoreCase));
                    if (member != null) content = Format(member.Signature ?? member.Name, member.Summary);
                }
                else
                {
                    var global = AspDefinitions.Find(word);
                    if (global != null) content = Format(global.Signature ?? global.Name, global.Summary);
                    else if (AspDefinitions.Keywords.TryGetValue(word, out var kwDoc) && !string.IsNullOrEmpty(kwDoc))
                        content = word + Environment.NewLine + kwDoc;
                }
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
