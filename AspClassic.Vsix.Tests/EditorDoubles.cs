using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Tests
{
    // Duplos de VIEW para os consumidores que o TestDoubles.cs nao alcanca: o
    // tagger e o calculo do par leem Caret, BufferGraph e VisualElement de uma
    // IWpfTextView, e o SDK nao exporta fabrica concreta desses tipos fora do
    // IDE. DispatchProxy gera a implementacao da interface em runtime; so os
    // membros que os testes tocam respondem, e o resto lanca
    // NotSupportedException para que um teste futuro que dependa de outro
    // membro falhe nomeado em vez de passar em silencio.
    //
    // DispatchProxy exige classe base publica e nao-sealed (sondado: sealed ->
    // ArgumentException "cannot be sealed"; private -> TypeLoadException
    // "Access is denied").

    public class CaretForTests : DispatchProxy
    {
        public CaretPosition PositionValue { get; set; }

        // Guardado para o teste poder remontar um CaretPosition em outra
        // posicao: o ctor exige um IMappingPoint e ele nao aceita null.
        public IMappingPoint MappingPoint { get; set; }

        public event EventHandler<CaretPositionChangedEventArgs> PositionChanged;

        public static CaretForTests Create() =>
            DispatchProxy.Create<ITextCaret, CaretForTests>() as CaretForTests;

        public void RaisePositionChanged()
        {
            PositionChanged?.Invoke(this, null);
        }

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            switch (targetMethod.Name)
            {
                case "get_Position": return PositionValue;
                case "add_PositionChanged": PositionChanged += (EventHandler<CaretPositionChangedEventArgs>)args[0]; return null;
                case "remove_PositionChanged": PositionChanged -= (EventHandler<CaretPositionChangedEventArgs>)args[0]; return null;
                case "GetType": return typeof(CaretForTests);
                case "ToString": return "CaretForTests";
                case "Equals": return ReferenceEquals(this, args[0]);
                case "GetHashCode": return RuntimeHelpers.GetHashCode(this);
            }
            throw new NotSupportedException(targetMethod.Name);
        }
    }

    // Um ponto de mapeamento imovel. IMappingPoint e obrigatorio no ctor de
    // CaretPosition (nao aceita null).
    public class MappingPointForTests : DispatchProxy
    {
        public SnapshotPoint? Ponto { get; set; }

        public static MappingPointForTests Create() =>
            DispatchProxy.Create<IMappingPoint, MappingPointForTests>() as MappingPointForTests;

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            switch (targetMethod.Name)
            {
                case "GetPoint": return Ponto;
                case "get_AnchorBuffer": return Ponto?.Snapshot.TextBuffer;
                case "GetType": return typeof(MappingPointForTests);
                case "ToString": return "MappingPointForTests";
                case "Equals": return ReferenceEquals(this, args[0]);
                case "GetHashCode": return RuntimeHelpers.GetHashCode(this);
            }
            throw new NotSupportedException(targetMethod.Name);
        }
    }

    // Grafo de projecao plano: lista de buffers a devolver em GetTextBuffers e
    // um ponto fixo para MapDownToBuffer. Cobre o caminho de projecao SEM exigir
    // o grafo real do editor (que so existe dentro do IDE).
    public class GraphForTests : DispatchProxy
    {
        public List<ITextBuffer> Buffers { get; } = new List<ITextBuffer>();

        public SnapshotPoint? Mapped { get; set; }

        // Vazio = o mapeamento alcanca QUALQUER destino (o que
        // ViewForTestsFactory.Nova monta). Com itens, so devolve Mapped para os
        // destinos listados: e assim que o teste do desempate do
        // AspBufferLocator faz o caret alcancar um lado do compare e nao o
        // outro.
        public List<ITextBuffer> Alcancaveis { get; } = new List<ITextBuffer>();

        public static GraphForTests Create() =>
            DispatchProxy.Create<IBufferGraph, GraphForTests>() as GraphForTests;

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            switch (targetMethod.Name)
            {
                case "GetTextBuffers":
                    // A interface declara Collection<ITextBuffer>, nao
                    // List<ITextBuffer>: devolver List faz o proxy estourar
                    // InvalidCastException, o catch (R8) do consumidor engole
                    // e o teste falha em silencio.
                    var filtro = (Predicate<ITextBuffer>)args[0];
                    var saida = new Collection<ITextBuffer>();
                    foreach (var b in Buffers)
                        if (filtro(b)) saida.Add(b);
                    return saida;
                case "MapDownToBuffer":
                    // So a sobrecarga de SnapshotPoint; a de SnapshotSpan
                    // devolve colecao e nao tem consumidor aqui.
                    if (args.Length != 4) throw new NotSupportedException("MapDownToBuffer(SnapshotSpan)");
                    // args[2] e o buffer de destino.
                    if (Alcancaveis.Count > 0 && !Alcancaveis.Contains((ITextBuffer)args[2])) return null;
                    return Mapped;
                case "get_TopBuffer": return Buffers.Count > 0 ? Buffers[0] : null;
                case "GetType": return typeof(GraphForTests);
                case "ToString": return "GraphForTests";
                case "Equals": return ReferenceEquals(this, args[0]);
                case "GetHashCode": return RuntimeHelpers.GetHashCode(this);
            }
            throw new NotSupportedException(targetMethod.Name);
        }
    }

    // ITextDocument so pelo FilePath: e o unico membro que o AspBufferLocator
    // le para decidir se o buffer e o .asp de disco.
    public class TextDocumentForTests : DispatchProxy
    {
        public string Path { get; set; }

        public static TextDocumentForTests Create(string path) =>
            DispatchProxy.Create<ITextDocument, TextDocumentForTests>() as TextDocumentForTests
            is TextDocumentForTests d ? Aplicar(d, path) : null;

        private static TextDocumentForTests Aplicar(TextDocumentForTests d, string path)
        {
            d.Path = path;
            return d;
        }

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            switch (targetMethod.Name)
            {
                case "get_FilePath": return Path;
                case "GetType": return typeof(TextDocumentForTests);
                case "ToString": return "TextDocumentForTests(" + Path + ")";
                case "Equals": return ReferenceEquals(this, args[0]);
                case "GetHashCode": return RuntimeHelpers.GetHashCode(this);
            }
            throw new NotSupportedException(targetMethod.Name);
        }
    }

    // Options da view. O IEditorOptions real exige o editor completo; aqui
    // basta guardar o que foi escrito para o teste poder ler de volta — e
    // registrar que a escrita ACONTECEU, que e o que o guardiao do outlining
    // promete.
    public class OptionsForTests : IEditorOptions
    {
        public Dictionary<string, object> Escritos { get; } =
            new Dictionary<string, object>(StringComparer.Ordinal);

        public void SetOptionValue(string optionId, object value) => Escritos[optionId] = value;

        public void SetOptionValue<T>(EditorOptionKey<T> key, T value) =>
            Escritos[key.Name] = value;

        public object GetOptionValue(string optionId) =>
            Escritos.TryGetValue(optionId, out var v) ? v : null;

        public T GetOptionValue<T>(string optionId) =>
            Escritos.TryGetValue(optionId, out var v) ? (T)v : default(T);

        public T GetOptionValue<T>(EditorOptionKey<T> key) =>
            Escritos.TryGetValue(key.Name, out var v) ? (T)v : default(T);

        public bool IsOptionDefined(string optionId, bool localScopeOnly) =>
            Escritos.ContainsKey(optionId);

        public bool IsOptionDefined<T>(EditorOptionKey<T> key, bool localScopeOnly) =>
            Escritos.ContainsKey(key.Name);

        public bool ClearOptionValue(string optionId) => Escritos.Remove(optionId);

        public bool ClearOptionValue<T>(EditorOptionKey<T> key) => Escritos.Remove(key.Name);

        public IEnumerable<EditorOptionDefinition> SupportedOptions =>
            new EditorOptionDefinition[0];

        public IEditorOptions GlobalOptions => throw new NotSupportedException();

        public IEditorOptions Parent
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        public event EventHandler<EditorOptionChangedEventArgs> OptionChanged;

        // Nao ha consumidor que escute isto num teste: esta aqui so porque a
        // interface o exige. Tocada para nao deixar event CS0067.
        internal void SilenciarWarnings()
        {
            OptionChanged?.Invoke(this, null);
        }
    }

    public class ViewForTests : DispatchProxy
    {
        private EventHandler _closed;

        // Os consumidores pedem a interface, e DispatchProxy.Create so devolve
        // object: o cast para a classe do duplo serve para configurar o duplo,
        // estes dois para entrega-lo ao codigo de producao.
        public IWpfTextView Wpf => (IWpfTextView)(object)this;

        public ITextView Text => (ITextView)(object)this;

        public PropertyCollection Properties { get; set; } = new PropertyCollection();

        public ITextCaret Caret { get; set; }

        public IBufferGraph BufferGraph { get; set; }

        public FrameworkElement VisualElement { get; set; }

        public IEditorOptions Options { get; set; }

        public bool IsClosed { get; set; }

        public double ViewportTop { get; set; }

        public IWpfTextViewLineCollection TextViewLines { get; set; }

        public static ViewForTests Create() =>
            DispatchProxy.Create<IWpfTextView, ViewForTests>() as ViewForTests;

        public void RaiseClosed()
        {
            _closed?.Invoke(this, EventArgs.Empty);
        }

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            switch (targetMethod.Name)
            {
                case "get_Properties": return Properties;
                case "get_Caret": return Caret;
                case "get_BufferGraph": return BufferGraph;
                case "get_VisualElement": return VisualElement;
                case "get_Options": return Options;
                case "get_IsClosed": return IsClosed;
                case "get_ViewportTop": return ViewportTop;
                case "get_TextViewLines": return TextViewLines;
                case "add_Closed": _closed += (EventHandler)args[0]; return null;
                case "remove_Closed": _closed -= (EventHandler)args[0]; return null;
                // DispatchProxy.Create confere o tipo devolvido por GetType.
                case "GetType": return typeof(ViewForTests);
                case "ToString": return "ViewForTests";
                case "Equals": return ReferenceEquals(this, args[0]);
                case "GetHashCode": return RuntimeHelpers.GetHashCode(this);
            }
            throw new NotSupportedException(targetMethod.Name);
        }
    }

    // Duplo da coleção de linhas para o caminho do MOUSE (AspCtrlClickProcessor.
    // TryGetPoint): procura a linha pela coordenada Y do ponteiro. Aqui não há
    // linha nenhuma — o teste que só quer exercitar o handler de teclado não
    // pode depender de onde o mouse REAL está, e "nenhuma linha sob o Y" é uma
    // resposta determinística. Qualquer outro membro estoura, como no resto do
    // arquivo.
    //
    // O tipo é IWpfTextViewLineCollection (e não ITextViewLines, que não existe
    // nesta versão do SDK): IWpfTextView.TextViewLines devolve a coleção WPF.
    public class TextViewLinesForTests : DispatchProxy
    {
        public static IWpfTextViewLineCollection Vazio() =>
            DispatchProxy.Create<IWpfTextViewLineCollection, TextViewLinesForTests>();

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            switch (targetMethod.Name)
            {
                case "GetTextViewLineContainingYCoordinate": return null;
                case "GetType": return typeof(TextViewLinesForTests);
                case "ToString": return "TextViewLinesForTests";
                case "Equals": return ReferenceEquals(this, args[0]);
                case "GetHashCode": return RuntimeHelpers.GetHashCode(this);
            }
            throw new NotSupportedException(targetMethod.Name);
        }
    }

    internal static class ViewForTestsFactory
    {
        // CaretPosition so tem um ctor: (VirtualSnapshotPoint, IMappingPoint,
        // PositionAffinity) — IMappingPoint nao aceita null.
        //
        // DispatchProxy.Create devolve a INTERFACE; o cast para a classe do
        // duplo funciona porque o proxy gerado deriva dela, mas o compilador
        // nao sabe disso (classe nao-sealed -> cast explicito permitido).
        internal static (ViewForTests view, CaretForTests caret, GraphForTests graph) Nova(
            ITextBuffer buffer, int caretPosition)
        {
            return Nova(buffer, caretPosition, null);
        }

        internal static (ViewForTests view, CaretForTests caret, GraphForTests graph) Nova(
            ITextBuffer buffer, int caretPosition, IEditorOptions options)
        {
            var ponto = new SnapshotPoint(buffer.CurrentSnapshot, caretPosition);
            var caret = CaretForTests.Create();
            caret.MappingPoint = (IMappingPoint)MappingPointForTests.Create();
            caret.PositionValue = new CaretPosition(
                new VirtualSnapshotPoint(ponto),
                caret.MappingPoint,
                PositionAffinity.Predecessor);

            var graph = GraphForTests.Create();
            graph.Buffers.Add(buffer);
            graph.Mapped = ponto;

            var view = ViewForTests.Create();
            view.Caret = (ITextCaret)caret;
            view.BufferGraph = (IBufferGraph)graph;
            view.Options = options ?? new OptionsForTests();
            return (view, caret, graph);
        }
    }

    // MTA por padrao no xUnit; qualquer FrameworkElement exige STA
    // (InputManager..ctor lanca InvalidOperationException "The calling thread
    // must be STA").
    internal static class Sta
    {
        internal static void Run(Action acao)
        {
            ExceptionDispatchInfo erro = null;
            var thread = new Thread(() =>
            {
                try { acao(); }
                catch (Exception ex) { erro = ExceptionDispatchInfo.Capture(ex); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            erro?.Throw();
        }
    }

    // KeyEventArgs exige um PresentationSource nao-nulo para ser construido.
    internal sealed class FonteFalsaParaTestes : PresentationSource
    {
        private Visual _raiz;

        public override Visual RootVisual
        {
            get => _raiz;
            set => _raiz = value;
        }

        protected override CompositionTarget GetCompositionTargetCore() => null;

        public override bool IsDisposed => false;
    }
}
