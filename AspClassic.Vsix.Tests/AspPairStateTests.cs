using AspClassic.Vsix.PairHighlight;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Utilities;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// AspPairState: o par de delimitadores guardado por DONO. A chave é uma
    /// PropertyCollection real (de CoreUtility), então o
    /// GetOrCreateSingletonProperty do Get é exercitado de verdade.
    ///
    /// O dono é a VIEW, não o buffer: num split há duas views do mesmo .asp
    /// com carets independentes, e um estado por buffer faria o par de uma
    /// apagar o da outra. Como o editor dá uma PropertyCollection por view,
    /// "collections diferentes → instâncias diferentes" é exatamente a
    /// garantia que o split precisa.
    /// </summary>
    public class AspPairStateTests
    {
        private static PropertyCollection NovasPropriedades() => new PropertyCollection();

        private static ITextSnapshot Snapshot() => new TextBufferForTests("0123456789").CurrentSnapshot;

        [Fact]
        public void EstadoNovo_NaoTemPar()
        {
            var state = AspPairState.Get(NovasPropriedades());

            Assert.Null(state.First);
            Assert.Null(state.Second);
        }

        [Fact]
        public void Get_NaMesmaPropertyCollection_DevolveAMesmaInstancia()
        {
            var properties = NovasPropriedades();

            Assert.Same(AspPairState.Get(properties), AspPairState.Get(properties));
        }

        [Fact]
        public void Get_EmPropertyCollectionsDiferentes_SaoIndependentes()
        {
            Assert.NotSame(AspPairState.Get(NovasPropriedades()), AspPairState.Get(NovasPropriedades()));
        }

        // O caso do split: duas views do MESMO buffer, cada uma com a sua
        // PropertyCollection. Com o estado chaveado pelo buffer (o bug), as
        // duas views compartilhavam um par só e o destaque trocava de view.
        [Fact]
        public void Get_EmDuasViewsDoMesmoBuffer_SaoIndependentes()
        {
            var buffer = new TextBufferForTests("0123456789");
            var viewA = new PropertyCollection();
            var viewB = new PropertyCollection();

            Assert.Same(buffer.Properties, buffer.Properties); // o buffer é um só...
            Assert.NotSame(AspPairState.Get(viewA), AspPairState.Get(viewB)); // ...as views não
        }

        [Fact]
        public void Set_GuardaOsDoisSpans()
        {
            var snapshot = Snapshot();
            var state = AspPairState.Get(NovasPropriedades());

            state.Set(new SnapshotSpan(snapshot, 0, 1), new SnapshotSpan(snapshot, 5, 1));

            Assert.True(state.First.HasValue);
            Assert.Equal(0, state.First.Value.Start.Position);
            Assert.Equal(1, state.First.Value.Length);
            Assert.True(state.Second.HasValue);
            Assert.Equal(5, state.Second.Value.Start.Position);
        }

        [Fact]
        public void Set_DisparaChanged()
        {
            var state = AspPairState.Get(NovasPropriedades());
            int disparos = 0;
            state.Changed += (s, e) => disparos++;

            state.Set(null, null);

            Assert.Equal(1, disparos);
        }

        [Fact]
        public void Set_ComNulos_LimpaOPar()
        {
            var snapshot = Snapshot();
            var state = AspPairState.Get(NovasPropriedades());
            state.Set(new SnapshotSpan(snapshot, 0, 1), new SnapshotSpan(snapshot, 5, 1));

            state.Set(null, null);

            Assert.Null(state.First);
            Assert.Null(state.Second);
        }

        [Fact]
        public void Set_SemInscrito_NaoLanca()
        {
            AspPairState.Get(NovasPropriedades()).Set(null, null);
        }
    }
}
