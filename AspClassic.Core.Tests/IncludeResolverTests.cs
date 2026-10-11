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

        // Diagnose é a porta de quem precisa AVISAR: Resolve só devolve o que
        // deu certo (R8), então o motivo da falha não tinha por onde sair.
        [Fact]
        public void Diagnose_ArquivoFaltando_ReportaNaoEncontradoEOCaminhoTentado()
        {
            const string src = "<!--#include file=\"nao-existe.asp\"-->";

            var d = Assert.Single(IncludeResolver.Diagnose(src, Path.Combine(_dir, "main.asp")));

            Assert.Equal(IncludeResolver.IncludeStatus.NotFound, d.Status);
            Assert.Equal(Path.Combine(_dir, "nao-existe.asp"), d.AttemptedPath);
            Assert.Equal(0, d.DeclarationCount);
            // O span é o do token, que termina ANTES do "-->" (AspLexer.cs:69):
            // é ele que o hover usa para saber que o caret está na diretiva.
            Assert.Equal("<!--#include file=\"nao-existe.asp\"", src.Substring(d.Start, d.Length));
        }

        [Fact]
        public void Diagnose_CaminhoEnraizado_ReportaEnraizadoESemTentativa()
        {
            var alvo = Path.Combine(_dir, "fora.asp");
            File.WriteAllText(alvo, "<% Function FFora()\nEnd Function %>");
            var src = "<!--#include file=\"" + alvo + "\"-->";

            var d = Assert.Single(IncludeResolver.Diagnose(src, Path.Combine(_dir, "main.asp")));

            Assert.Equal(IncludeResolver.IncludeStatus.Rooted, d.Status);
            Assert.Null(d.AttemptedPath);
            // O diagnóstico não afrouxou a regra: o alvo continua fora.
            Assert.Empty(IncludeResolver.Resolve(src, Path.Combine(_dir, "main.asp")));
        }

        [Fact]
        public void Diagnose_ArquivoAcimaDoTeto_ReportaGrande()
        {
            var gordo = Path.Combine(_dir, "gordo.asp");
            File.WriteAllText(gordo,
                "<% Function FGordo()\nEnd Function %>" + new string('x', 2 * 1024 * 1024));

            var d = Assert.Single(IncludeResolver.Diagnose(
                "<!--#include file=\"gordo.asp\"-->", Path.Combine(_dir, "main.asp")));

            Assert.Equal(IncludeResolver.IncludeStatus.TooLarge, d.Status);
            Assert.Equal(gordo, d.AttemptedPath);
        }

        // Existe no diretório mas não abre (aqui, travado por outro handle):
        // para o Resolve é o mesmo vazio de sempre, mas o aviso tem de saber
        // distinguir "não está lá" de "não consegui ler".
        [Fact]
        public void Diagnose_ArquivoTravado_ReportaIlegivel()
        {
            var lib = Path.Combine(_dir, "travado.asp");
            File.WriteAllText(lib, "<% Function FTravada()\nEnd Function %>");

            using (new FileStream(lib, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var d = Assert.Single(IncludeResolver.Diagnose(
                    "<!--#include file=\"travado.asp\"-->", Path.Combine(_dir, "main.asp")));

                Assert.Equal(IncludeResolver.IncludeStatus.Unreadable, d.Status);
                Assert.Equal(lib, d.AttemptedPath);
            }
        }

        // A contagem é o que ESTA diretiva traz: o alvo mais os incluídos dele.
        [Fact]
        public void Diagnose_Resolvido_ContaAlvoEIncluidos()
        {
            File.WriteAllText(Path.Combine(_dir, "lib.asp"),
                "<% Function FA()\nEnd Function %>\n<!--#include file=\"fundo.asp\"-->");
            File.WriteAllText(Path.Combine(_dir, "fundo.asp"), "<% Sub SB()\nEnd Sub %>");

            var d = Assert.Single(IncludeResolver.Diagnose(
                "<!--#include file=\"lib.asp\"-->", Path.Combine(_dir, "main.asp")));

            Assert.Equal(IncludeResolver.IncludeStatus.Resolved, d.Status);
            Assert.Equal(Path.Combine(_dir, "lib.asp"), d.AttemptedPath);
            Assert.Equal(2, d.DeclarationCount);
        }

        // Uma entrada por diretiva escrita no arquivo (a ordem é a do texto) e
        // "virtual=" continua fora.
        [Fact]
        public void Diagnose_UmaPorDiretiva_ComVirtualDeFora()
        {
            const string src =
                "<!--#include virtual=\"/lib/foo.asp\"-->\r\n" +
                "<!--#include file=\"a.asp\"-->\r\n" +
                "<!--#include file=\"b.asp\"-->";

            var diag = IncludeResolver.Diagnose(src, Path.Combine(_dir, "main.asp"));

            Assert.Equal(2, diag.Count);
            Assert.Equal("a.asp", diag[0].IncludePath);
            Assert.Equal("b.asp", diag[1].IncludePath);
            Assert.True(diag[1].Start > diag[0].Start);
            foreach (var d in diag)
                Assert.Contains(d.IncludePath, src.Substring(d.Start, d.Length));
        }

        [Fact]
        public void Diagnose_SemInclude_ListaVazia()
        {
            Assert.Empty(IncludeResolver.Diagnose("<% x = 1 %>", Path.Combine(_dir, "main.asp")));
            Assert.Empty(IncludeResolver.Diagnose("", Path.Combine(_dir, "main.asp")));
            Assert.Empty(IncludeResolver.Diagnose("<!--#include file=\"a.asp\"-->", null));
        }
    }
}
