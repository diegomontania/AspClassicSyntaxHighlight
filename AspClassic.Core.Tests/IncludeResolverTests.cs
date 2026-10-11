using System;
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

        // No IIS, file= é relativo ao documento que inclui (absoluto é
        // virtual=, fora do escopo). Antes, um include enraizado era resolvido
        // e lia qualquer arquivo da máquina.
        [Fact]
        public void Resolve_CaminhoEnraizado_Ignorado()
        {
            var alvo = Path.Combine(_dir, "fora.asp");
            File.WriteAllText(alvo, "<% Function FFora()\nEnd Function %>");
            var src = "<!--#include file=\"" + alvo + "\"-->";

            Assert.Empty(IncludeResolver.Resolve(src, Path.Combine(_dir, "main.asp")));
        }

        [Fact]
        public void Resolve_ArquivoAcimaDoTeto_Ignorado()
        {
            var gordo = Path.Combine(_dir, "gordo.asp");
            File.WriteAllText(gordo,
                "<% Function FGordo()\nEnd Function %>" + new string('x', 2 * 1024 * 1024));

            var files = IncludeResolver.Resolve("<!--#include file=\"gordo.asp\"-->", Path.Combine(_dir, "main.asp"));

            Assert.Empty(files);
        }

        // Cache por (path, LastWriteTime): mesmo caminho com carimbo novo é
        // relido — editar o include e voltar ao arquivo hospedeiro mostra a
        // declaração nova.
        [Fact]
        public void Resolve_ArquivoAlterado_AtualizaDeclaracoes()
        {
            var lib = Path.Combine(_dir, "lib.asp");
            var basePath = Path.Combine(_dir, "main.asp");
            const string src = "<!--#include file=\"lib.asp\"-->";
            File.WriteAllText(lib, "<% Function FAntes()\nEnd Function %>");

            Assert.Contains(IncludeResolver.Resolve(src, basePath)[0].Declarations, d => d.Name == "fantes");

            File.WriteAllText(lib, "<% Function FDepois()\nEnd Function %>");
            File.SetLastWriteTimeUtc(lib, DateTime.UtcNow.AddSeconds(5)); // carimbo novo, sem depender da resolução do FS

            var depois = IncludeResolver.Resolve(src, basePath);
            Assert.Contains(depois[0].Declarations, d => d.Name == "fdepois");
            Assert.DoesNotContain(depois[0].Declarations, d => d.Name == "fantes");
        }

        // O outro lado do mesmo contrato, pinado de propósito: carimbo igual não
        // é relido — é o preço do cache (e o que tira o disco do mouse move).
        [Fact]
        public void Resolve_MesmoCarimbo_NaoReleOArquivo()
        {
            var lib = Path.Combine(_dir, "lib.asp");
            var basePath = Path.Combine(_dir, "main.asp");
            const string src = "<!--#include file=\"lib.asp\"-->";
            File.WriteAllText(lib, "<% Function FOriginal()\nEnd Function %>");
            var carimbo = File.GetLastWriteTimeUtc(lib);

            Assert.Contains(IncludeResolver.Resolve(src, basePath)[0].Declarations, d => d.Name == "foriginal");

            File.WriteAllText(lib, "<% Function FTrocada()\nEnd Function %>");
            File.SetLastWriteTimeUtc(lib, carimbo);

            Assert.Contains(IncludeResolver.Resolve(src, basePath)[0].Declarations, d => d.Name == "foriginal");
        }
    }
}
