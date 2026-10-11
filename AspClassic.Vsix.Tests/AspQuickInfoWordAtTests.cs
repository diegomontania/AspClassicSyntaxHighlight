using System;
using AspClassic.Vsix.IntelliSense;
using Microsoft.VisualStudio.Text;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// AspQuickInfoSource.WordAt — a variante que, além do texto e do dono,
    /// devolve o START do identificador. O WordSpans.At devolve o
    /// identificador INTEIRO que contém pos, então o início não é derivável
    /// de "pos - word.Length": com o cursor no meio da palavra esse cálculo
    /// dava Start negativo e o Span resultante lançava
    /// ArgumentOutOfRangeException — engolida pelo catch do R8, o que deixava
    /// o hover mudo.
    /// </summary>
    public class AspQuickInfoWordAtTests
    {
        // O caso do bug: pos = 4 está no MEIO de "Response" (índices 0..7).
        [Fact]
        public void PosicaoNoMeioDaPalavra_StartNaoENegativo()
        {
            const string src = "Response.Write";
            var (word, memberOf, start) = AspQuickInfoSource.WordAt(src, 4);

            Assert.Equal("Response", word);
            Assert.Null(memberOf);
            Assert.Equal(0, start);

            // A derivação removida de AspQuickInfoSource.cs:80 continua sendo
            // o defeito: com pos no meio da palavra ela é negativa. Se este
            // número mudar, a semântica de WordAt mudou e o teste avisa.
            Assert.Equal(-4, 4 - word.Length);
        }

        // O contrato inteiro: para TODA posição, o Span montado com o start
        // devolvido tem de ser válido dentro do texto e cobrir a palavra.
        // É exatamente o que GetQuickInfoItemAsync faz na linha 80.
        [Theory]
        [InlineData("Response.Write")]
        [InlineData("  Request.QueryString(\"a\")  ")]
        [InlineData("x")]
        [InlineData("")]
        public void SpanMontadoComOStart_EValidoEmTodaPosicao(string src)
        {
            for (int pos = 0; pos <= src.Length; pos++)
            {
                var (word, _, start) = AspQuickInfoSource.WordAt(src, pos);

                var span = new Span(start, word.Length);
                Assert.True(span.Start >= 0 && span.End <= src.Length);
                Assert.Equal(word, src.Substring(span.Start, span.Length));
            }
        }

        [Fact]
        public void PalavraAposOPonto_StartApontaParaOMembro()
        {
            const string src = "Response.Write";
            var (word, memberOf, start) = AspQuickInfoSource.WordAt(src, 11);

            Assert.Equal("Write", word);
            Assert.Equal("Response", memberOf);
            Assert.Equal(src.IndexOf("Write", StringComparison.Ordinal), start);
        }

        // Posição == Length é aceita pelo WordSpans.At (clampa) e o start
        // continua sendo o início da palavra anterior — sem estourar o Span.
        [Fact]
        public void PosicaoNoFimDoTexto_StartAindaCabe()
        {
            var (word, _, start) = AspQuickInfoSource.WordAt("ab", 2);
            Assert.Equal("ab", word);
            Assert.Equal(0, start);
        }
    }
}
