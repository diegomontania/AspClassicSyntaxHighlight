using System;
using System.Reflection;
using AspClassic.Vsix.IntelliSense;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// AspQuickInfoSource.DefinitionLine e privado; o teste o alcanca por
    /// reflexao. E a unica forma de cobrir este detalhe de UI por dentro sem
    /// abrir a visibilidade de um membro que o design quer fechado.
    /// </summary>
    public class AspQuickInfoDefinitionLineTests
    {
        private static readonly MethodInfo DefinitionLine = typeof(AspQuickInfoSource)
            .GetMethod("DefinitionLine", BindingFlags.NonPublic | BindingFlags.Static);

        private static string Invoke(string text, int position)
        {
            Assert.NotNull(DefinitionLine);
            return (string)DefinitionLine.Invoke(null, new object[] { text, position });
        }

        [Fact]
        public void AlvoExiste()
        {
            Assert.NotNull(DefinitionLine);
        }

        [Fact]
        public void LinhaDaDefinicao_VoltaTrimada()
        {
            const string src = "x = 1\r\n  Function Foo()  \r\ny = 2";
            Assert.Equal("Function Foo()", Invoke(src, src.IndexOf("Foo")));
        }

        [Fact]
        public void LinhaDaDefinicao_NaUltimaLinhaSemQuebra()
        {
            const string src = "a = 1\r\nSub Bar()";
            Assert.Equal("Sub Bar()", Invoke(src, src.IndexOf("Bar")));
        }

        [Fact]
        public void LinhaEmBranco_VoltaNulo()
        {
            const string src = "a = 1\r\n   \r\nb = 2";
            Assert.Null(Invoke(src, src.IndexOf("   ") + 1));
        }

        [Fact]
        public void PosicaoZero_NaoLanca()
        {
            Assert.Equal("a = 1", Invoke("a = 1", 0));
        }

        [Fact]
        public void PosicaoNoFimDoTexto_NaoLanca()
        {
            Assert.Equal("a = 1", Invoke("a = 1", 5));
        }
    }
}
