using System.IO;
using System.Linq;
using AspClassic.Core.Declarations;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class IncludeResolverTests : IDisposable
    {
        private readonly string _dir;

        public IncludeResolverTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "asp-include-tests-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        [Fact]
        public void Resolve_ColetaDeclaracoesDoIncluido()
        {
            File.WriteAllText(Path.Combine(_dir, "lib.asp"),
                "<% Function CalcTotal(x)\nEnd Function\nSub LogMsg(m)\nEnd Sub %>");
            var src = "<!--#include file=\"lib.asp\"-->";

            var files = IncludeResolver.Resolve(src, Path.Combine(_dir, "main.asp"));

            Assert.Single(files);
            Assert.Contains(files[0].Declarations, d => d.Name == "calctotal");
            Assert.Contains(files[0].Declarations, d => d.Name == "logmsg");
        }

        [Fact]
        public void Resolve_RecursivoComCiclo_NaoEstoura()
        {
            File.WriteAllText(Path.Combine(_dir, "a.asp"),
                "<% Function FA()\nEnd Function %>\n<!--#include file=\"b.asp\"-->");
            File.WriteAllText(Path.Combine(_dir, "b.asp"),
                "<% Function FB()\nEnd Function %>\n<!--#include file=\"a.asp\"-->");

            var files = IncludeResolver.Resolve("<!--#include file=\"a.asp\"-->", Path.Combine(_dir, "main.asp"));

            var names = files.SelectMany(f => f.Declarations).Select(d => d.Name).ToList();
            Assert.Contains("fa", names);
            Assert.Contains("fb", names);
            // ciclo não duplica: cada arquivo uma vez
            Assert.Equal(2, files.Count);
        }

        [Fact]
        public void Resolve_ArquivoFaltando_Ignora()
        {
            var files = IncludeResolver.Resolve("<!--#include file=\"nao-existe.asp\"-->", Path.Combine(_dir, "main.asp"));
            Assert.Empty(files);
        }

        [Fact]
        public void Resolve_SemInclude_ListaVazia()
        {
            var files = IncludeResolver.Resolve("<% x = 1 %>", Path.Combine(_dir, "main.asp"));
            Assert.Empty(files);
        }

        [Fact]
        public void ExtractIncludes_VirtualIgnorado()
        {
            var src = "<!--#include virtual=\"/lib/foo.asp\"--><!--#include file=\"bar.asp\"-->";
            var includes = IncludeResolver.ExtractIncludes(src);
            Assert.Single(includes);
            Assert.Equal("bar.asp", includes[0]);
        }
    }
}
