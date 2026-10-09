using System.Linq;
using AspClassic.Core.Model;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class JsRegionScannerTests
    {
        private static AspClassic.Core.Structure.Region[] Js(string src)
        {
            return AspParser.Parse(src).JsRegions.ToArray();
        }

        [Fact]
        public void ScriptCliente_ChavesViramRegioes()
        {
            var src = "<script>\nfunction f() {\n  if (x) {\n    y = 1;\n  }\n}\n</script>";
            var regions = Js(src);
            Assert.Equal(2, regions.Length); // function { } e if { }
        }

        [Fact]
        public void RunatServer_NaoGeraJsRegioes()
        {
            var src = "<script runat=\"server\" language=\"vbscript\">\nIf a Then\nx = 1\nEnd If\n</script>";
            Assert.Empty(Js(src));
        }

        [Fact]
        public void ChavesEmStrings_Ignoradas()
        {
            var src = "<script>\nvar s = \"{ nao conta }\";\nfunction f() {\nreturn 1;\n}\n</script>";
            var regions = Js(src);
            Assert.Single(regions);
        }

        [Fact]
        public void R3_ChaveAtravessaAsp_NaoColapsa()
        {
            var src = "<script>\nfunction f() {\n<% x = 1 %>\n}\n</script>";
            Assert.Empty(Js(src));
        }

        [Fact]
        public void ComentarioJs_ChavesIgnoradas()
        {
            var src = "<script>\n// { comentario\nfunction f() {\nreturn 1;\n}\n</script>";
            Assert.Single(Js(src));
        }
    }
}
