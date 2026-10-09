using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
    // Signature help (Marco 6): nome da função antes do "(" aberto -> assinatura
    // e parâmetros com doc.
    // OBS: o WebForms tem signature help NATIVO para ASP cujos spans vêm de
    // buffer errado na view de projeção — VS 18 lança ArgumentException no
    // presenter mesmo SEM esta extensão (verificado 2026-10-09). Não é nosso;
    // sem mitigação conhecida por enquanto.
    [Export(typeof(ISignatureHelpSourceProvider))]
    [ContentType("WebForms")]
    [Name("AspClassicSignatureHelp")]
    internal sealed class AspSignatureHelpSourceProvider : ISignatureHelpSourceProvider
    {
        public ISignatureHelpSource TryCreateSignatureHelpSource(ITextBuffer textBuffer)
        {
            return new AspSignatureHelpSource();
        }
    }

    internal sealed class AspSignatureHelpSource : ISignatureHelpSource
    {
        public void AugmentSignatureHelpSession(
            ISignatureHelpSession session, IList<ISignature> signatures)
        {
            // R8: falhar sem quebrar o editor.
            try
            {
                var snapshot = session.TextView.TextSnapshot;
                var trigger = session.GetTriggerPoint(snapshot);
                if (!trigger.HasValue) return;
                var text = session.TextView.TextBuffer.CurrentSnapshot.GetText();
                var pos = trigger.Value.Position;
                var name = FunctionBeforeParen(text, pos);
                if (name == null) return;

                var entry = AspDefinitions.Find(name)
                    ?? AspDefinitions.Entries.FirstOrDefault(e =>
                        e.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && e.ClassName != null);
                if (entry == null) return;

                // Nomes dos parâmetros vêm da assinatura (o doc <param> nem
                // sempre existe); docs casados por nome.
                var argNames = ParseArgNames(entry.Signature);
                var parameters = argNames.Select(n =>
                {
                    var doc = entry.Parameters.FirstOrDefault(p =>
                        p.Name != null && p.Name.Equals(n, StringComparison.OrdinalIgnoreCase))?.Doc;
                    return (IParameter)new AspParameter(n, doc);
                }).ToList();
                var signature = new AspSignature(
                    // O presenter faz ApplicableToSpan.GetSpan(TextView.TextSnapshot):
                    // o span precisa nascer do MESMO snapshot (no WebForms,
                    // TextBuffer e TextSnapshot da view são buffers diferentes).
                    session.TextView.TextSnapshot
                        .CreateTrackingSpan(0, 0, SpanTrackingMode.EdgeInclusive),
                    entry.Signature ?? entry.Name, entry.Summary ?? "", parameters);
                signatures.Add(signature);
            }
            catch
            {
                // R8: falhar sem quebrar o editor
            }
        }

        // Encontra o nome da função imediatamente antes do "(" aberto que
        // contém (ou precede) o caret.
        internal static string FunctionBeforeParen(string text, int pos)
        {
            int depth = 0;
            int start = -1;
            for (int i = pos - 1; i >= 0; i--)
            {
                if (text[i] == ')') depth++;
                else if (text[i] == '(')
                {
                    if (depth == 0) { start = i; break; }
                    depth--;
                }
            }
            if (start < 0) return null;
            int j = start - 1;
            while (j >= 0 && char.IsWhiteSpace(text[j])) j--;
            int k = j;
            while (k >= 0 && (char.IsLetterOrDigit(text[k]) || text[k] == '_')) k--;
            var name = text.Substring(k + 1, j - k);
            return name.Length > 0 ? name : null;
        }

        // Nomes dos argumentos a partir da linha de assinatura:
        // "Function CStr(expression) ' As String" -> ["expression"].
        internal static List<string> ParseArgNames(string signature)
        {
            var names = new List<string>();
            if (string.IsNullOrEmpty(signature)) return names;
            int open = signature.IndexOf('(');
            int close = signature.IndexOf(')', open + 1);
            if (open < 0 || close < 0 || close <= open + 1) return names;
            var args = signature.Substring(open + 1, close - open - 1);
            foreach (var raw in args.Split(','))
            {
                var parts = raw.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;
                var last = parts[parts.Length - 1].Trim();
                if (last.Length > 0) names.Add(last);
            }
            return names;
        }

        public ISignature GetBestMatch(ISignatureHelpSession session) => null;

        public void Dispose() { }
    }

    // VS 18 removeu as classes concretas Signature/Parameter da API pública;
    // implementação mínima das interfaces.
    internal sealed class AspSignature : ISignature
    {
        private readonly ReadOnlyCollection<IParameter> _parameters;

        public AspSignature(ITrackingSpan applicableToSpan, string content, string documentation, IReadOnlyList<IParameter> parameters)
        {
            ApplicableToSpan = applicableToSpan;
            Content = content;
            PrettyPrintedContent = content;
            Documentation = documentation;
            _parameters = new ReadOnlyCollection<IParameter>(parameters.ToList());
            CurrentParameter = _parameters.FirstOrDefault();
        }

        public ITrackingSpan ApplicableToSpan { get; }
        public string Content { get; }
        public string PrettyPrintedContent { get; }
        public string Documentation { get; }
        public ReadOnlyCollection<IParameter> Parameters => _parameters;
        public IParameter CurrentParameter { get; private set; }
        public event EventHandler<CurrentParameterChangedEventArgs> CurrentParameterChanged;

        public void SetCurrentParameter(IParameter parameter)
        {
            if (CurrentParameter == parameter) return;
            CurrentParameter = parameter;
            CurrentParameterChanged?.Invoke(this, new CurrentParameterChangedEventArgs(CurrentParameter, parameter));
        }
    }

    internal sealed class AspParameter : IParameter
    {
        public AspParameter(string name, string documentation)
        {
            Name = name;
            Documentation = documentation;
        }

        public ISignature Signature => null;
        public string Name { get; }
        public string Documentation { get; }
        public Span Locus => new Span();
        public Span PrettyPrintedLocus => new Span();
    }
}
