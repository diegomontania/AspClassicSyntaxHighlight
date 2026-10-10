using AspClassic.Vsix.IntelliSense;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// AspNavigation.WordAt — a conversao de SnapshotPoint para texto que so
    /// existe no Vsix (depende de Microsoft.VisualStudio.Text). Cada variante
    /// de WordAt do Vsix e testada contra WordSpans.At, o dono da regra.
    /// </summary>
    public class AspNavigationWordAtTests
    {
        [Fact]
        public void PalavraSimples_VoltaInteira()
        {
            const string src = "Response.Write";
            Assert.Equal("Response", AspNavigation.WordAt(src, 2));
            Assert.Equal("Write", AspNavigation.WordAt(src, 11));
        }

        [Fact]
        public void ForaDePalavra_VoltaVazio()
        {
            const string src = "a + b";
            Assert.Equal("", AspNavigation.WordAt(src, 2));
        }

        // position == Length fica FORA do texto: WordSpans.At devolve um span
        // clampado que ainda cobre a palavra inteira ("ab"), nao o ultimo char.
        // Comportamento pinado — o chamador (AspNavigation.MoveTo) ja clampa
        // pos = min(position, Length - 1) antes de chegar aqui.
        [Fact]
        public void PosicaoNoFimDoTexto_CobreAPalavraInteira()
        {
            Assert.Equal("ab", AspNavigation.WordAt("ab", 2));
        }

        [Fact]
        public void TextoVazio_NaoLanca()
        {
            Assert.Equal("", AspNavigation.WordAt("", 0));
        }
    }
}
