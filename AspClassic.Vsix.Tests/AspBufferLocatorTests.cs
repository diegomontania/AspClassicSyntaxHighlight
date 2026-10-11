using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Projection;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// V7 — a sonda. A varredura do AspBufferLocator devolve o PRIMEIRO .asp de
    /// disco do BufferGraph, e num compare/diff os dois lados podem estar no
    /// mesmo grafo (premissa nunca medida). O que se prova aqui é que a
    /// ambiguidade é DETECTADA (contador + rastro no Trace), sem fixar qual
    /// lado deveria vencer: a escolha só muda depois da medida no IDE, com o
    /// rastro que esta instrumentação deixa no Output do VS.
    /// </summary>
    public class AspBufferLocatorTests
    {
        private static ITextBuffer Asp(string path)
        {
            var buffer = new TextBufferForTests("x");
            buffer.Properties.AddProperty(typeof(ITextDocument), TextDocumentForTests.Create(path));
            return buffer;
        }

        private static ITextView View(params ITextBuffer[] buffers)
        {
            var graph = GraphForTests.Create();
            graph.Buffers.AddRange(buffers);
            var view = ViewForTests.Create();
            view.BufferGraph = (IBufferGraph)graph;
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

        // O caso do compare: dois .asp de disco no mesmo grafo. A escolha segue
        // a ordem de enumeração (a de antes), mas agora conta e deixa rastro.
        [Fact]
        public void DoisAspDeDisco_ContaAAmbiguidadeEDeixaRastro()
        {
            var view = View(Asp(@"C:\site\esquerda.asp"), Asp(@"C:\site\direita.asp"));
            var antes = AspBufferLocator.Ambiguidades;

            Assert.True(AspBufferLocator.TryFind(view, out _, out var path));
            Assert.Equal(@"C:\site\esquerda.asp", path);
            Assert.Equal(antes + 1, AspBufferLocator.Ambiguidades);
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
