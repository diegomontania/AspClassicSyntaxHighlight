using AspClassic.Core.Outlining;
using AspClassic.Core.Structure;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class OutlineKindsTests
    {
        // "Método" para o Collapse to Definitions: Sub, Function e Property.
        // O resto não pode ser colapsado pelo atalho nativo.
        [Theory]
        [InlineData(BlockKind.Sub, true)]
        [InlineData(BlockKind.Function, true)]
        [InlineData(BlockKind.Property, true)]
        [InlineData(BlockKind.Class, false)]
        [InlineData(BlockKind.If, false)]
        [InlineData(BlockKind.For, false)]
        [InlineData(BlockKind.Html, false)]
        [InlineData(BlockKind.Js, false)]
        public void IsMethod_SoSubFunctionProperty(BlockKind kind, bool esperado)
        {
            Assert.Equal(esperado, OutlineKinds.IsMethod(kind));
        }
    }
}
