using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Tests
{
    // --- Duplos minimos do editor -------------------------------------------
    // Fora do IDE nao existe composicao MEF e o SDK nao exporta fabrica
    // concreta de ITextBuffer. Estes duplos cobrem apenas o que os testes
    // tocam: Properties (PropertyCollection REAL, de CoreUtility, entao
    // GetOrCreateSingletonProperty/AddProperty funcionam de verdade),
    // CurrentSnapshot com o texto, e o evento Changed. Todo o resto lanca
    // NotSupportedException para que um teste futuro que dependa de outro
    // membro falhe nomeado em vez de passar em silencio.

    internal sealed class TextBufferForTests : ITextBuffer
    {
        private readonly TextSnapshotForTests _snapshot;

        public TextBufferForTests(string text)
        {
            _snapshot = new TextSnapshotForTests(this, text);
            Properties = new PropertyCollection();
        }

        public PropertyCollection Properties { get; private set; }

        public ITextSnapshot CurrentSnapshot => _snapshot;

        public IContentType ContentType => null;

        public bool EditInProgress => false;

        // Dispara o evento Changed para exercitar o handler dos consumidores.
        public void RaiseChanged()
        {
            Changed?.Invoke(this, null);
        }

        public ITextEdit CreateEdit() => throw new NotSupportedException();
        public ITextEdit CreateEdit(EditOptions options, int? reiteratedVersionNumber, object editTag) =>
            throw new NotSupportedException();
        public IReadOnlyRegionEdit CreateReadOnlyRegionEdit() => throw new NotSupportedException();
        public void TakeThreadOwnership() => throw new NotSupportedException();
        public bool CheckEditAccess() => false;
        public void ChangeContentType(IContentType newContentType, object editTag) =>
            throw new NotSupportedException();
        public ITextSnapshot Insert(int position, string text) => throw new NotSupportedException();
        public ITextSnapshot Delete(Span deleteSpan) => throw new NotSupportedException();
        public ITextSnapshot Replace(Span replaceSpan, string replaceWith) =>
            throw new NotSupportedException();
        public bool IsReadOnly(int position) => false;
        public bool IsReadOnly(int position, bool isEdit) => false;
        public bool IsReadOnly(Span span) => false;
        public bool IsReadOnly(Span span, bool isEdit) => false;
        public NormalizedSpanCollection GetReadOnlyExtents(Span span) =>
            throw new NotSupportedException();

        public event EventHandler<SnapshotSpanEventArgs> ReadOnlyRegionsChanged;
        public event EventHandler<TextContentChangedEventArgs> Changed;
        public event EventHandler<TextContentChangedEventArgs> ChangedLowPriority;
        public event EventHandler<TextContentChangedEventArgs> ChangedHighPriority;
        public event EventHandler<TextContentChangingEventArgs> Changing;
        public event EventHandler PostChanged;
        public event EventHandler<ContentTypeChangedEventArgs> ContentTypeChanged;

        // Nao ha consumidor que escute estes num teste: sao declarados porque a
        // interface os exige. Tocados para nao deixar event CS0067.
        internal void SilenciarWarnings()
        {
            ReadOnlyRegionsChanged?.Invoke(this, null);
            ChangedLowPriority?.Invoke(this, null);
            ChangedHighPriority?.Invoke(this, null);
            Changing?.Invoke(this, null);
            PostChanged?.Invoke(this, EventArgs.Empty);
            ContentTypeChanged?.Invoke(this, null);
        }
    }

    internal sealed class TextSnapshotForTests : ITextSnapshot
    {
        private readonly ITextBuffer _buffer;
        private readonly string _text;

        public TextSnapshotForTests(ITextBuffer buffer, string text)
        {
            _buffer = buffer;
            _text = text;
        }

        public ITextBuffer TextBuffer => _buffer;
        public IContentType ContentType => null;
        public ITextVersion Version => throw new NotSupportedException();
        public int Length => _text.Length;
        public int LineCount => throw new NotSupportedException();
        public char this[int position] => _text[position];

        public string GetText() => _text;
        public string GetText(int startIndex, int length) => _text.Substring(startIndex, length);
        public string GetText(Span span) => _text.Substring(span.Start, span.Length);
        public char[] ToCharArray(int startIndex, int length) => _text.ToCharArray(startIndex, length);
        public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count) =>
            _text.CopyTo(sourceIndex, destination, destinationIndex, count);
        public void Write(TextWriter writer) => writer.Write(_text);
        public void Write(TextWriter writer, Span span) => writer.Write(GetText(span));

        public ITrackingPoint CreateTrackingPoint(int position, PointTrackingMode trackingMode) =>
            throw new NotSupportedException();
        public ITrackingPoint CreateTrackingPoint(int position, PointTrackingMode trackingMode,
            TrackingFidelityMode trackingFidelity) => throw new NotSupportedException();
        public ITrackingSpan CreateTrackingSpan(Span span, SpanTrackingMode trackingMode) =>
            throw new NotSupportedException();
        public ITrackingSpan CreateTrackingSpan(Span span, SpanTrackingMode trackingMode,
            TrackingFidelityMode trackingFidelity) => throw new NotSupportedException();
        public ITrackingSpan CreateTrackingSpan(int start, int length, SpanTrackingMode trackingMode) =>
            throw new NotSupportedException();
        public ITrackingSpan CreateTrackingSpan(int start, int length, SpanTrackingMode trackingMode,
            TrackingFidelityMode trackingFidelity) => throw new NotSupportedException();

        public ITextSnapshotLine GetLineFromLineNumber(int lineNumber) =>
            throw new NotSupportedException();
        public ITextSnapshotLine GetLineFromPosition(int position) =>
            throw new NotSupportedException();
        public int GetLineNumberFromPosition(int position) => throw new NotSupportedException();
        public IEnumerable<ITextSnapshotLine> Lines => throw new NotSupportedException();
    }

    // Registry de tipos de classificacao. Guarda por nome o que foi registrado
    // e devolve null para o que nao existe — o comportamento real do servico
    // no IDE quando um tipo nao foi exportado.
    internal sealed class ClassificationTypeRegistryForTests : IClassificationTypeRegistryService
    {
        private readonly Dictionary<string, IClassificationType> _types =
            new Dictionary<string, IClassificationType>(StringComparer.Ordinal);

        public ClassificationTypeRegistryForTests(params string[] nomes)
        {
            foreach (var nome in nomes) Registrar(nome);
        }

        public void Registrar(string nome)
        {
            _types[nome] = new ClassificationTypeForTests(nome);
        }

        public IClassificationType GetClassificationType(string type) =>
            type != null && _types.TryGetValue(type, out var t) ? t : null;

        public IClassificationType CreateClassificationType(string type,
            IEnumerable<IClassificationType> baseTypes) => throw new NotSupportedException();
        public IClassificationType CreateTransientClassificationType(
            IEnumerable<IClassificationType> baseTypes) => throw new NotSupportedException();
        public IClassificationType CreateTransientClassificationType(
            params IClassificationType[] baseTypes) => throw new NotSupportedException();
        public ILayeredClassificationType GetClassificationType(ClassificationLayer layer, string type) =>
            throw new NotSupportedException();
        public ILayeredClassificationType CreateClassificationType(ClassificationLayer layer, string type,
            IEnumerable<IClassificationType> baseTypes) => throw new NotSupportedException();
    }

    internal sealed class ClassificationTypeForTests : IClassificationType
    {
        public ClassificationTypeForTests(string classification)
        {
            Classification = classification;
        }

        public string Classification { get; }
        public IEnumerable<IClassificationType> BaseTypes => new IClassificationType[0];
        public bool IsOfType(string type) => Classification == type;
    }
}
