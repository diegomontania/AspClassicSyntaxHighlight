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

        // O `language=` é quem decide (mesma regra do AspLexer.EnterScriptTag),
        // não o `runat`: antes, um bloco declarado vbscript com chave fora de
        // string virava região JS. O conteúdo aqui é VB inválido de propósito —
        // o que se pina é a decisão, não o conteúdo.
        [Fact]
        public void LanguageVbscript_NaoVarreChaves()
        {
            var src = "<script language=\"vbscript\">\nIf a Then { x = 1 }\n</script>";
            Assert.Empty(Js(src));
        }

        // Servidor com language JS é JS (o lexer já roteia assim) — antes todo
        // bloco com runat=server era pulado, e o JScript de servidor ficava sem
        // colapso nenhum.
        [Fact]
        public void RunatServer_LanguageJscript_ChavesViramRegioes()
        {
            var src = "<script runat=\"server\" language=\"jscript\">\nfunction f() {\nreturn 1;\n}\n</script>";
            Assert.Single(Js(src));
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

        // As duas linhas da região saíam de contar '\n' desde o início do
        // arquivo; agora vêm do índice de linhas. Mesmo número.
        [Fact]
        public void Linhas_SaemDoIndiceDeLinhas()
        {
            var src = "<script>\nfunction f() {\n  x = 1;\n}\n</script>";
            var region = Assert.Single(Js(src));
            Assert.Equal(2, region.StartLine); // a chave abre na linha 2
            Assert.Equal(4, region.EndLine);   // e fecha na 4
        }

        // Guarda de COMPLEXIDADE: cada par de chaves contava '\n' desde o início
        // do arquivo duas vezes — 8000 chaves custavam ~2,8 s (medido), a cada
        // keystroke.
        [Fact]
        public void ArquivoGrande_NaoVoltaAoQuadratico()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("<script>\n");
            for (int i = 0; i < 4000; i++) sb.Append("function f").Append(i).Append("() {\n  var a = 1;\n}\n");
            sb.Append("</script>");
            var src = sb.ToString(); // 8000 chaves
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Js(src);
            sw.Stop();
            Assert.True(sw.ElapsedMilliseconds < 1000,
                $"{sw.ElapsedMilliseconds} ms em 8000 chaves (quadrático era ~2850 ms, linear ~3 ms)");
        }
    }
}
