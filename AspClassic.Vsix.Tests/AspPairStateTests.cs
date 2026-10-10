using AspClassic.Vsix.PairHighlight;
using Microsoft.VisualStudio.Text;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// AspPairState: o par de delimitadores guardado por buffer. O duplo de
    /// ITextBuffer expoe um PropertyCollection real, entao o
    /// GetOrCreateSingletonProperty do Get e exercitado de verdade.
    /// </summary>
    public class AspPairStateTests
    {
        private static ITextBuffer NovoBuffer() => new TextBufferForTests("0123456789");

        [Fact]
        public void EstadoNovo_NaoTemPar()
        {
            var state = AspPairState.Get(NovoBuffer());

            Assert.Null(state.First);
            Assert.Null(state.Second);
        }

        [Fact]
        public void Get_NoMesmoBuffer_DevolveAMesmaInstancia()
        {
            var buffer = NovoBuffer();

            Assert.Same(AspPairState.Get(buffer), AspPairState.Get(buffer));
        }

        [Fact]
        public void Get_EmBuffersDiferentes_SaoIndependentes()
        {
            Assert.NotSame(AspPairState.Get(NovoBuffer()), AspPairState.Get(NovoBuffer()));
        }

        [Fact]
        public void Set_GuardaOsDoisSpans()
        {
            var buffer = NovoBuffer();
            var snapshot = buffer.CurrentSnapshot;
            var state = AspPairState.Get(buffer);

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
            var state = AspPairState.Get(NovoBuffer());
            int disparos = 0;
            state.Changed += (s, e) => disparos++;

            state.Set(null, null);

            Assert.Equal(1, disparos);
        }

        [Fact]
        public void Set_ComNulos_LimpaOPar()
        {
            var buffer = NovoBuffer();
            var snapshot = buffer.CurrentSnapshot;
            var state = AspPairState.Get(buffer);
            state.Set(new SnapshotSpan(snapshot, 0, 1), new SnapshotSpan(snapshot, 5, 1));

            state.Set(null, null);

            Assert.Null(state.First);
            Assert.Null(state.Second);
        }

        [Fact]
        public void Set_SemInscrito_NaoLanca()
        {
            AspPairState.Get(NovoBuffer()).Set(null, null);
        }
    }
}
