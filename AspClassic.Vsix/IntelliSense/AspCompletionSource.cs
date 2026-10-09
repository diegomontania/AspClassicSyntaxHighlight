using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using AspClassic.Core.Declarations;
using AspClassic.Core.Definitions;
using AspClassic.Core.Model;
using Microsoft.VisualStudio.Language.Intellisense;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.IntelliSense
{
    // Completion (Marco 6): intrínsecos globais + keywords + funções/subs do
    // arquivo + membros de objetos ASP conhecidos após ".".
    [Export(typeof(ICompletionSourceProvider))]
    [ContentType("WebForms")]
    [Name("AspClassicCompletion")]
    internal sealed class AspCompletionSourceProvider : ICompletionSourceProvider
    {
        public ICompletionSource TryCreateCompletionSource(ITextBuffer textBuffer)
        {
            return new AspCompletionSource(textBuffer);
        }
    }

    internal sealed class AspCompletionSource : ICompletionSource
    {
        private readonly ITextBuffer _buffer;
        private ITextSnapshot _cachedSnapshot;
        private ParseResult _cachedParse;

        public AspCompletionSource(ITextBuffer buffer)
        {
            _buffer = buffer;
        }

        public void AugmentCompletionSession(ICompletionSession session, IList<CompletionSet> completionSets)
        {
            // R8: falhar sem quebrar o editor.
            try
            {
                var snapshot = session.TextView.TextSnapshot;
                var trigger = session.GetTriggerPoint(snapshot);
                if (!trigger.HasValue) return;
                var mapped = session.TextView.BufferGraph.MapDownToBuffer(
                    trigger.Value, PointTrackingMode.Positive, _buffer, PositionAffinity.Predecessor);
                if (!mapped.HasValue) return;

                if (_cachedSnapshot != _buffer.CurrentSnapshot)
                {
                    _cachedSnapshot = _buffer.CurrentSnapshot;
                    _cachedParse = AspParser.Parse(_cachedSnapshot.GetText());
                }

                var text = _cachedSnapshot.GetText();
                var pos = mapped.Value.Position;
                var (prefix, memberOf) = ComputePrefix(text, pos);

                var completions = new List<Completion>();
                if (memberOf != null)
                {
                    foreach (var m in AspDefinitions.MembersOf(memberOf))
                        completions.Add(Make(m.Name, m.Signature ?? m.Name, m.Summary));
                }
                else
                {
                    foreach (var e in AspDefinitions.Entries.Where(e => e.ClassName == null))
                        completions.Add(Make(e.Name, e.Signature ?? e.Name, e.Summary));
                    foreach (var kw in AspDefinitions.Keywords.Keys)
                        completions.Add(Make(kw, kw, AspDefinitions.Keywords[kw]));
                    foreach (var name in FileDeclarations.Collect(_cachedParse))
                        completions.Add(Make(name, name, null));
                }

                completions = completions
                    .Where(c => c.DisplayText.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    .GroupBy(c => c.DisplayText, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .ToList();
                if (completions.Count == 0) return;

                var applicableTo = new SnapshotSpan(
                    _cachedSnapshot, new Span(pos - prefix.Length, prefix.Length));
                completionSets.Add(new CompletionSet(
                    "ASP Classic", "ASP Classic", FindTrackingSpan(session, applicableTo),
                    completions, null));
            }
            catch
            {
                // R8: falhar sem quebrar o editor
            }
        }

        private ITrackingSpan FindTrackingSpan(ICompletionSession session, SnapshotSpan span)
        {
            var viewSpan = session.TextView.BufferGraph.MapUpToBuffer(
                span, SpanTrackingMode.EdgeInclusive, session.TextView.TextBuffer);
            if (viewSpan.Count > 0)
                return session.TextView.TextSnapshot.CreateTrackingSpan(
                    viewSpan[0].Span, SpanTrackingMode.EdgeInclusive);
            return session.TextView.TextSnapshot.CreateTrackingSpan(
                new Span(span.Start.Position, span.Length), SpanTrackingMode.EdgeInclusive);
        }

        private static Completion Make(string name, string insertion, string description)
        {
            return new Completion(name, insertion, description, null, null);
        }

        // Prefixo de identificador antes do caret; se o texto antes é "palavra."
        // devolve o prefixo (após o ponto) e o nome do objeto.
        internal static (string prefix, string memberOf) ComputePrefix(string text, int pos)
        {
            int i = pos;
            while (i > 0 && (char.IsLetterOrDigit(text[i - 1]) || text[i - 1] == '_')) i--;
            var prefix = text.Substring(i, pos - i);
            if (i >= 2 && text[i - 1] == '.')
            {
                int j = i - 2;
                while (j > 0 && (char.IsLetterOrDigit(text[j - 1]) || text[j - 1] == '_')) j--;
                var memberOf = text.Substring(j, i - 1 - j);
                return (prefix, memberOf);
            }
            return (prefix, null);
        }

        public void Dispose() { }
    }
}
