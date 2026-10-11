using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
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
        private readonly BufferParseCache _cache;

        public AspCompletionSource(ITextBuffer buffer)
        {
            _buffer = buffer;
            // Parse compartilhado por buffer: um por edit, não um por consumidor
            // (o completion mantinha snapshot/parse próprios e parseava 2×).
            _cache = BufferParseCache.Get(buffer, AspParser.Parse);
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

                _cache.Get(out var bufferSnapshot, out var text, out var parse);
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
                    foreach (var name in FileDeclarations.Collect(parse))
                        completions.Add(Make(name, name, null));
                }

                completions = completions
                    .Where(c => c.DisplayText.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    .GroupBy(c => c.DisplayText, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .ToList();
                if (completions.Count == 0) return;

                var applicableTo = new SnapshotSpan(
                    bufferSnapshot, new Span(pos - prefix.Length, prefix.Length));
                // Sem mapeamento para a view não se inventa span: uma posição do
                // buffer de disco usada como posição da view (projeção WebForms
                // sem a região) substituiria os caracteres errados ao aceitar.
                // Degradar (não oferecer completion) é melhor que corromper.
                var trackingSpan = FindTrackingSpan(session, applicableTo);
                if (trackingSpan == null) return;

                completionSets.Add(new CompletionSet(
                    "ASP Classic", "ASP Classic", trackingSpan,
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
            if (viewSpan.Count == 0)
                return null;
            return session.TextView.TextSnapshot.CreateTrackingSpan(
                viewSpan[0].Span, SpanTrackingMode.EdgeInclusive);
        }

        private static Completion Make(string name, string insertion, string description)
        {
            return new Completion(name, insertion, description, null, null);
        }

        // Prefixo de identificador antes do caret; se o texto antes é "palavra."
        // devolve o prefixo (após o ponto) e o nome do objeto.
        internal static (string prefix, string memberOf) ComputePrefix(string text, int pos)
        {
            var span = WordSpans.PrefixBefore(text, pos);
            return (text.Substring(span.Start, span.Length), span.Owner);
        }

        public void Dispose() { }
    }
}
