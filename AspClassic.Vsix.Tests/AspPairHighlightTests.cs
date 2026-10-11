using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AspClassic.Vsix.IntelliSense;
using AspClassic.Vsix.PairHighlight;
using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Tagging;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// Par destacado ponta a ponta: o controller liga o caret ao cálculo, o
    /// tagger lê o estado. Cobre os três defeitos que só aparecem com uma view
    /// de verdade — split (V5), handler preso no VisualElement (V6) e edição
    /// sem movimento de caret (V8).
    /// </summary>
    public class AspPairHighlightTests
    {
        // "If" começa na posição 3; "x = 1" é a linha 2 e não pertence a par.
        private const string Fonte = "<% If a Then %>\r\nx = 1\r\n<% End If %>";
        private const int CaretNoAbre = 3;
        private const int CaretNoMeio = 17;

        private static TextBufferForTests BufferAsp(string texto)
        {
            var buffer = new TextBufferForTests(texto);
            // Sem o ITextDocument com .asp o AspBufferLocator recusa a view e
            // nada do par roda (é o filtro de content type efetivo).
            buffer.Properties.AddProperty(
                typeof(ITextDocument), TextDocumentForTests.Create(@"C:\proj\a.asp"));
            return buffer;
        }

        private static void MoverCaret(CaretForTests caret, GraphForTests graph,
            ITextBuffer buffer, int posicao)
        {
            var ponto = new SnapshotPoint(buffer.CurrentSnapshot, posicao);
            // O grafo e plano e imovel: no IDE o MapDownToBuffer acompanha o
            // caret, aqui o duplo tem de ser movido junto, senao o par seria
            // calculado no ponto antigo (a posicao do caret e o mapeamento
            // divergiriam).
            graph.Mapped = ponto;
            caret.PositionValue = new CaretPosition(
                new VirtualSnapshotPoint(ponto),
                caret.MappingPoint,
                PositionAffinity.Predecessor);
            caret.RaisePositionChanged();
        }

        // --- V5: duas views do mesmo buffer ----------------------------------

        [Fact]
        public void DuasViewsDoMesmoBuffer_GuardamParesIndependentes()
        {
            var buffer = BufferAsp(Fonte);
            var (viewA, _, _) = ViewForTestsFactory.Nova(buffer, CaretNoAbre);
            var (viewB, _, _) = ViewForTestsFactory.Nova(buffer, CaretNoMeio);
            var controller = new AspPairHighlightController();

            controller.TextViewCreated(viewA.Wpf);
            controller.TextViewCreated(viewB.Wpf);

            var stateA = AspPairState.Get(viewA.Properties);
            var stateB = AspPairState.Get(viewB.Properties);

            Assert.NotSame(stateA, stateB); // o estado é da view, não do buffer
            Assert.True(stateA.First.HasValue);   // caret no "If" -> par
            Assert.Null(stateB.First);            // caret no meio -> sem par
        }

        // O caso que o bug corrompia: mover o caret de B não pode mexer no par
        // de A. Com o estado chaveado pelo buffer, A e B eram o mesmo objeto.
        [Fact]
        public void CaretDeUmaView_NaoAlteraOParDaOutra()
        {
            var buffer = BufferAsp(Fonte);
            var (viewA, caretA, graphA) = ViewForTestsFactory.Nova(buffer, CaretNoAbre);
            var (viewB, caretB, graphB) = ViewForTestsFactory.Nova(buffer, CaretNoMeio);
            var controller = new AspPairHighlightController();
            controller.TextViewCreated(viewA.Wpf);
            controller.TextViewCreated(viewB.Wpf);

            var stateA = AspPairState.Get(viewA.Properties);
            var stateB = AspPairState.Get(viewB.Properties);
            var parDeA = stateA.First;

            MoverCaret(caretB, graphB, buffer, CaretNoAbre);

            Assert.True(stateB.First.HasValue); // B passou a ter par
            Assert.Equal(parDeA.Value.Start.Position, stateA.First.Value.Start.Position);
            Assert.Equal(parDeA.Value.Length, stateA.First.Value.Length);

            // E o inverso: A sai do par sem levar o de B junto.
            MoverCaret(caretA, graphA, buffer, CaretNoMeio);

            Assert.Null(stateA.First);
            Assert.True(stateB.First.HasValue);
        }

        [Fact]
        public void ViewFechada_DeixaDeRecalcularOPar()
        {
            var buffer = BufferAsp(Fonte);
            var (view, caret, graph) = ViewForTestsFactory.Nova(buffer, CaretNoAbre);
            new AspPairHighlightController().TextViewCreated(view.Wpf);
            var state = AspPairState.Get(view.Properties);

            MoverCaret(caret, graph, buffer, CaretNoMeio);
            Assert.Null(state.First);

            view.RaiseClosed();
            // Sem desassinar, este movimento ainda escreveria no estado da view
            // morta (o handler segue ligado no caret).
            MoverCaret(caret, graph, buffer, CaretNoAbre);

            Assert.Null(state.First);
        }

        // --- V8: edição sem movimento de caret -------------------------------

        [Fact]
        public void MudancaNoBuffer_SemMoverOCaret_ReavaliaOPar()
        {
            var buffer = BufferAsp(Fonte);
            var (view, _, _) = ViewForTestsFactory.Nova(buffer, CaretNoAbre);

            // Constrói o tagger como o provider o construiria, e só então
            // calcula o par (o TagsChanged do cálculo não entra na contagem).
            var tagger = new AspPairTagger(buffer, view.Text);
            AspPairCalculator.Update(view.Wpf);
            var state = AspPairState.Get(view.Properties);
            Assert.True(state.First.HasValue);

            int avisos = 0;
            SnapshotSpan avisado = default;
            tagger.TagsChanged += (s, e) => { avisos++; avisado = e.Span; };

            // Undo, formatação ou edição externa: o buffer muda e o caret fica.
            buffer.RaiseChanged();

            // O bug zerava o par aqui e nada reavaliava: o destaque sumia até o
            // caret andar.
            Assert.True(state.First.HasValue);
            Assert.Equal(3, state.First.Value.Start.Position);
            Assert.Equal(1, avisos);
            // O aviso cobre o snapshot inteiro: um range vazio não invalida os
            // markers antigos e o destaque fica preso na tela.
            Assert.Equal(0, avisado.Start.Position);
            Assert.Equal(buffer.CurrentSnapshot.Length, avisado.Length);
        }

        [Fact]
        public void GetTags_ComPar_DevolveOsDoisDelimitadores()
        {
            var buffer = BufferAsp(Fonte);
            var (view, _, _) = ViewForTestsFactory.Nova(buffer, CaretNoAbre);
            var tagger = new AspPairTagger(buffer, view.Text);
            AspPairCalculator.Update(view.Wpf);

            var spans = new NormalizedSnapshotSpanCollection(
                new SnapshotSpan(buffer.CurrentSnapshot, 0, buffer.CurrentSnapshot.Length));
            var tags = tagger.GetTags(spans).ToList();

            Assert.Equal(2, tags.Count);
            Assert.Equal("If", buffer.CurrentSnapshot.GetText(tags[0].Span));
            Assert.Equal("End If", buffer.CurrentSnapshot.GetText(tags[1].Span));
        }

        // --- AspPairCalculator: os caminhos de recusa -------------------------

        [Fact]
        public void BufferSemDocumentoAsp_NaoPublicaPar()
        {
            // Sem o ITextDocument .asp a view não hospeda o nosso documento.
            var buffer = new TextBufferForTests(Fonte);
            var (view, _, _) = ViewForTestsFactory.Nova(buffer, CaretNoAbre);

            AspPairCalculator.Update(view.Text);

            Assert.Null(AspPairState.Get(view.Properties).First);
        }

        [Fact]
        public void ViewNula_NaoLanca()
        {
            AspPairCalculator.Update(null); // R8: nunca quebra o editor
        }

        // --- V6: handlers no VisualElement ------------------------------------

        // Antes: MouseLeave e o próprio Closed eram lambdas anônimos, impossíveis
        // de remover. Depois do Closed eles seguiam ligados no VisualElement de
        // uma view descartada e continuavam rodando ResetCursor sobre ela.
        //
        // A view ganha TextViewLines vazio de propósito: sem ele o caminho do
        // teclado estoura NotSupportedException no duplo e a asserção de controle
        // passaria pelo motivo errado (o R8 engole a exceção e o cursor nem é
        // tocado). Com "nenhuma linha sob o Y" o handler vivo CHEGA ao ponto de
        // escrever no cursor, que é o que se quer ver morrer depois do Closed.
        [Fact]
        public void AposClosed_TecladoNaoTocaMaisOCursor()
        {
            Sta.Run(() =>
            {
                var grid = new Grid();
                var (view, _, _) = ViewForTestsFactory.Nova(BufferAsp(Fonte), CaretNoAbre);
                view.VisualElement = grid;
                view.TextViewLines = TextViewLinesForTests.Vazio();
                new AspCtrlClickProvider().GetAssociatedProcessor(view.Wpf);
                var tecla = Tecla(Key.LeftCtrl, Keyboard.KeyDownEvent);

                // Controle: com o handler vivo, o cursor volta ao do editor.
                grid.Cursor = Cursors.Hand;
                grid.RaiseEvent(tecla);
                Assert.Null(grid.Cursor);

                view.RaiseClosed();

                grid.Cursor = Cursors.Hand;
                grid.RaiseEvent(tecla);
                Assert.Equal(Cursors.Hand, grid.Cursor);
            });
        }

        // O que o Ctrl+Click lê para saber se o Ctrl está pressionado. Keyboard.
        // Modifiers é o estado cacheado do KeyboardDevice, atualizado em volta do
        // despacho do evento — dentro do handler da própria tecla ele não é fonte
        // confiável. Pinar isto aqui (e não pelo cursor) é o que tira o teste da
        // dependência do teclado FÍSICO de quem roda a suíte: o KeyEventArgs diz
        // qual tecla mudou e em que sentido, e a decisão é função só dele.
        [Fact]
        public void CtrlDaPropriaTecla_VemDoEvento()
        {
            Sta.Run(() =>
            {
                foreach (var tecla in new[] { Key.LeftCtrl, Key.RightCtrl })
                {
                    Assert.True(AspCtrlClickProvider.CtrlDepoisDoEvento(
                        Tecla(tecla, Keyboard.KeyDownEvent)));
                    Assert.False(AspCtrlClickProvider.CtrlDepoisDoEvento(
                        Tecla(tecla, Keyboard.KeyUpEvent)));
                }
            });
        }

        // R8 no caminho do TECLADO: a exceção de TryGetPoint/Resolves não pode
        // escapar pelo handler de KeyDown do VisualElement — é o handler do
        // usuário, e uma exceção que sai dali chega no editor. Aqui o duplo não
        // tem TextViewLines (estoura NotSupportedException de propósito).
        [Fact]
        public void Teclado_ComDependenciaQueEstoura_NaoEscapaExcecao()
        {
            Sta.Run(() =>
            {
                var grid = new Grid();
                var (view, _, _) = ViewForTestsFactory.Nova(BufferAsp(Fonte), CaretNoAbre);
                view.VisualElement = grid;
                new AspCtrlClickProvider().GetAssociatedProcessor(view.Wpf);

                grid.Cursor = Cursors.Hand;
                grid.RaiseEvent(Tecla(Key.LeftCtrl, Keyboard.KeyDownEvent));

                Assert.Equal(Cursors.Hand, grid.Cursor); // nada foi tocado
            });
        }

        // KeyEventArgs nasce com RoutedEvent nulo: sem seta-lo,
        // RaiseEvent estoura ArgumentNullException em vez de chegar ao handler
        // que o production code assinou.
        private static KeyEventArgs Tecla(Key tecla, RoutedEvent evento)
        {
            return new KeyEventArgs(
                Keyboard.PrimaryDevice, new FonteFalsaParaTestes(), 0, tecla)
            {
                RoutedEvent = evento,
            };
        }

        [Fact]
        public void AposClosed_MouseLeaveNaoTocaMaisOCursor()
        {
            Sta.Run(() =>
            {
                var grid = new Grid();
                var (view, _, _) = ViewForTestsFactory.Nova(BufferAsp(Fonte), CaretNoAbre);
                view.VisualElement = grid;
                new AspCtrlClickProvider().GetAssociatedProcessor(view.Wpf);
                var saida = new MouseEventArgs(Mouse.PrimaryDevice, 0)
                {
                    RoutedEvent = UIElement.MouseLeaveEvent,
                };

                grid.Cursor = Cursors.Hand;
                grid.RaiseEvent(saida);
                Assert.Null(grid.Cursor);

                view.RaiseClosed();

                grid.Cursor = Cursors.Hand;
                grid.RaiseEvent(saida);
                Assert.Equal(Cursors.Hand, grid.Cursor);
            });
        }
    }
}
