using System.Linq;
using AspClassic.Core.Declarations;
using AspClassic.Core.Model;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class FileDeclarationsTests
    {
        [Fact]
        public void Coleta_FuncoesESubs()
        {
            var src = "<% Private Function F()\nEnd Function\nSub S()\nEnd Sub\nx = 1 %>";
            var names = FileDeclarations.Collect(AspParser.Parse(src));
            // O lexer normaliza identifiers para minúsculas.
            Assert.Contains("f", names);
            Assert.Contains("s", names);
            Assert.DoesNotContain("x", names);
        }

        [Fact]
        public void NaoColeta_NomesAposOutrosKeywords()
        {
            var src = "<% If a Then b\nDim x %>";
            var names = FileDeclarations.Collect(AspParser.Parse(src));
            Assert.DoesNotContain("a", names);
            Assert.DoesNotContain("x", names);
        }
    }
}
