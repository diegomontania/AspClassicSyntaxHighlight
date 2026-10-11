using System;
using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Projection;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// V7 — fechado, com medida no IDE em 2026-10-11 (modo inline do diff: os
    /// dois lados caem no mesmo BufferGraph, e o caret desempatou para o lado em
    /// que ele está). A varredura do AspBufferLocator achava o PRIMEIRO .asp de
    /// disco do BufferGraph; havendo mais de um candidato, o desempate é o
    /// mapeamento do caret — que não é heurística: é a operação que os três
    /// consumidores fazem logo depois com o buffer escolhido. Os resíduos
    /// (nenhum lado ou os dois alcançáveis) mantêm a escolha antiga e ficam
    /// contados separadamente.
    ///
    /// O instrumento da medida (rastro em %TEMP% + apresentação no arquivo) saiu
    /// junto com o item: os dois testes que o pinavam foram removidos e o rastro
    /// do caso ambíguo continua só no Trace.
    /// </summary>
    public class AspBufferLocatorTests
    {
        private static ITextBuffer Asp(string path)
        {
            var buffer = new TextBufferForTests("x");
            buffer.Properties.AddProperty(typeof(ITextDocument), TextDocumentForTests.Create(path));
            return buffer;
        }

        private static ITextView View(params ITextBuffer[] buffers) => Montar(buffers).view.Text;

        private static (ViewForTests view, GraphForTests graph) Montar(params ITextBuffer[] buffers)
        {
            var graph = GraphForTests.Create();
            graph.Buffers.AddRange(buffers);
            var view = ViewForTests.Create();
            view.BufferGraph = (IBufferGraph)graph;
            return (view, graph);
        }

        // A view de um compare (dois .asp de disco) com caret que a projecao
        // leva ate `alcancados` e a mais nenhum — a mesma combinacao de
        // PointTrackingMode/Affinity que os consumidores usam.
        private static ITextView ViewDeCompareComCaret(
            ITextBuffer a, ITextBuffer b, params ITextBuffer[] alcancados)
        {
            var (view, graph) = Montar(a, b);
            graph.Alcancaveis.AddRange(alcancados);

            var ponto = new SnapshotPoint(a.CurrentSnapshot, 0);
            // O grafo plano so devolve Mapped quando o destino esta em
            // Alcancaveis, entao o ponto e o mesmo para os dois lados: o que
            // separa e a lista, nao a posicao.
            graph.Mapped = ponto;

            var caret = CaretForTests.Create();
            caret.MappingPoint = (IMappingPoint)MappingPointForTests.Create();
            caret.PositionValue = new CaretPosition(
                new VirtualSnapshotPoint(ponto),
                caret.MappingPoint,
                PositionAffinity.Predecessor);
            view.Caret = (ITextCaret)caret;
            return view.Text;
        }

        [Fact]
        public void UmAspDeDisco_DevolveOEscolheSemAmbiguidade()
        {
            var view = View(Asp(@"C:\site\a.asp"), new TextBufferForTests("<div>"));
            var antes = AspBufferLocator.Ambiguidades;

            Assert.True(AspBufferLocator.TryFind(view, out _, out var path));
            Assert.Equal(@"C:\site\a.asp", path);
            Assert.Equal(antes, AspBufferLocator.Ambiguidades);
        }

        [Fact]
        public void SemAspDeDisco_NaoAcha()
        {
            var view = View(new TextBufferForTests("<div>"));
            var antes = AspBufferLocator.Ambiguidades;

            Assert.False(AspBufferLocator.TryFind(view, out var buffer, out var path));
            Assert.Null(buffer);
            Assert.Null(path);
            Assert.Equal(antes, AspBufferLocator.Ambiguidades);
        }

        // O caso do compare: dois .asp de disco no mesmo grafo. Sem caret (a
        // view deste teste nao monta um), nao ha o que mapear, entao a escolha
        // segue a ordem de enumeracao (a de antes) e as duas marcas sobem.
        [Fact]
        public void DoisAspDeDisco_ContaAAmbiguidadeEDeixaRastro()
        {
            var view = View(Asp(@"C:\site\esquerda.asp"), Asp(@"C:\site\direita.asp"));
            var antes = AspBufferLocator.Ambiguidades;

            Assert.True(AspBufferLocator.TryFind(view, out _, out var path));
            Assert.Equal(@"C:\site\esquerda.asp", path);
            Assert.Equal(antes + 1, AspBufferLocator.Ambiguidades);
        }

        // O desempate: o caret alcanca SO o segundo lado, entao e ele que vale
        // — e o residuo nao sobe, porque houve criterio.
        [Fact]
        public void CaretAlcancaSoOSegundo_EscolheOSegundo()
        {
            var esquerda = Asp(@"C:\site\esquerda.asp");
            var direita = Asp(@"C:\site\direita.asp");
            var view = ViewDeCompareComCaret(esquerda, direita, direita);
            var ambiguidades = AspBufferLocator.Ambiguidades;
            var residuo = AspBufferLocator.NaoResolvidasPeloCaret;

            Assert.True(AspBufferLocator.TryFind(view, out _, out var path));
            Assert.Equal(@"C:\site\direita.asp", path);
            Assert.Equal(ambiguidades + 1, AspBufferLocator.Ambiguidades);
            Assert.Equal(residuo, AspBufferLocator.NaoResolvidasPeloCaret);
        }

        // Mesmo com o caret alcancando so o primeiro: quem decide e o
        // mapeamento, nao a ordem de enumeracao.
        [Fact]
        public void CaretAlcancaSoOPrimeiro_EscolheOPrimeiro()
        {
            var esquerda = Asp(@"C:\site\esquerda.asp");
            var direita = Asp(@"C:\site\direita.asp");
            var view = ViewDeCompareComCaret(esquerda, direita, esquerda);
            var residuo = AspBufferLocator.NaoResolvidasPeloCaret;

            Assert.True(AspBufferLocator.TryFind(view, out _, out var path));
            Assert.Equal(@"C:\site\esquerda.asp", path);
            Assert.Equal(residuo, AspBufferLocator.NaoResolvidasPeloCaret);
        }

        // Nenhum lado alcancavel: nao ha criterio, entao vale a escolha antiga
        // (o primeiro) e o RESIDUO sobe — e este o caso que a medida no IDE
        // precisa mostrar que nao acontece.
        [Fact]
        public void CaretNaoAlcancaNenhum_ContaResiduoEMantemOPrimeiro()
        {
            var esquerda = Asp(@"C:\site\esquerda.asp");
            var direita = Asp(@"C:\site\direita.asp");
            var view = ViewDeCompareComCaret(esquerda, direita, new TextBufferForTests("fora do grafo"));
            var residuo = AspBufferLocator.NaoResolvidasPeloCaret;

            Assert.True(AspBufferLocator.TryFind(view, out _, out var path));
            Assert.Equal(@"C:\site\esquerda.asp", path);
            Assert.Equal(residuo + 1, AspBufferLocator.NaoResolvidasPeloCaret);
        }

        // Os DOIS alcancaveis: o mapeamento nao separa os lados (acontece num
        // ponto que a projecao leva aos dois), entao tambem e residuo.
        [Fact]
        public void CaretAlcancaOsDois_ContaResiduoEMantemOPrimeiro()
        {
            var esquerda = Asp(@"C:\site\esquerda.asp");
            var direita = Asp(@"C:\site\direita.asp");
            var view = ViewDeCompareComCaret(esquerda, direita, esquerda, direita);
            var residuo = AspBufferLocator.NaoResolvidasPeloCaret;

            Assert.True(AspBufferLocator.TryFind(view, out _, out var path));
            Assert.Equal(@"C:\site\esquerda.asp", path);
            Assert.Equal(residuo + 1, AspBufferLocator.NaoResolvidasPeloCaret);
        }

        // Controle do contador: a marcação é por CHAMADA, então duas buscas na
        // mesma view contam duas vezes (não é "uma por view").
        [Fact]
        public void DuasBuscas_ContamDuasVezes()
        {
            var view = View(Asp(@"C:\site\a.asp"), Asp(@"C:\site\b.asp"));
            var antes = AspBufferLocator.Ambiguidades;

            AspBufferLocator.TryFind(view, out _, out _);
            AspBufferLocator.TryFind(view, out _, out _);

            Assert.Equal(antes + 2, AspBufferLocator.Ambiguidades);
        }

        [Fact]
        public void ViewNula_NaoAcha()
        {
            Assert.False(AspBufferLocator.TryFind(null, out _, out _));
        }
    }
}
