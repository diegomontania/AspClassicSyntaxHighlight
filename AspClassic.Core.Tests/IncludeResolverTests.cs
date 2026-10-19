using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AspClassic.Core.Declarations;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;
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

        private string Base => Path.Combine(_dir, "main.asp");

        // As duas vistas da análise. Antes eram duas portas (Resolve/Diagnose)
        // que parseavam o texto hospedeiro cada uma.
        private static IReadOnlyList<IncludeResolver.IncludedFile> Files(string src, string basePath)
            => IncludeResolver.Analyze(src, basePath).Files;

        private static IReadOnlyList<IncludeResolver.IncludeDiagnostic> Directives(string src, string basePath)
            => IncludeResolver.Analyze(src, basePath).Directives;

        // O contrato da porta que o Vsix usa: passar o ParseResult que o
        // chamador JÁ tem não pode mudar o resultado — é isso que permite o
        // hospedeiro não ser parseado de novo lá dentro.
        [Fact]
        public void Analyze_ComParseDoChamador_DaOMesmoResultado()
        {
            File.WriteAllText(Path.Combine(_dir, "lib.asp"), "<% Function FA()\nEnd Function %>");
            const string src = "<!--#include file=\"lib.asp\"--><!--#include file=\"nao-existe.asp\"-->";

            var semParse = IncludeResolver.Analyze(src, Base);
            var comParse = IncludeResolver.Analyze(src, AspParser.Parse(src), Base);

            Assert.Equal(semParse.Files.Select(f => f.Path), comParse.Files.Select(f => f.Path));
            Assert.Equal(
                semParse.Directives.Select(d => d.Status),
                comParse.Directives.Select(d => d.Status));
            Assert.Equal(
                semParse.Directives.Select(d => d.DeclarationCount),
                comParse.Directives.Select(d => d.DeclarationCount));
        }

        // As duas vistas saem da MESMA passada: uma diretiva que não resolve
        // aparece em Directives com o motivo e simplesmente não está em Files.
        [Fact]
        public void Analyze_AsDuasVistas_SaemDaMesmaPassada()
        {
            File.WriteAllText(Path.Combine(_dir, "lib.asp"), "<% Function FA()\nEnd Function %>");
            const string src = "<!--#include file=\"lib.asp\"--><!--#include file=\"nao-existe.asp\"-->";

            var r = IncludeResolver.Analyze(src, Base);

            Assert.Single(r.Files);
            Assert.Equal(2, r.Directives.Count);
            Assert.Equal(IncludeResolver.IncludeStatus.Resolved, r.Directives[0].Status);
            Assert.Equal(IncludeResolver.IncludeStatus.NotFound, r.Directives[1].Status);
        }

        [Fact]
        public void Files_ColetaDeclaracoesDoIncluido()
        {
            File.WriteAllText(Path.Combine(_dir, "lib.asp"),
                "<% Function CalcTotal(x)\nEnd Function\nSub LogMsg(m)\nEnd Sub %>");
            var src = "<!--#include file=\"lib.asp\"-->";

            var files = Files(src, Base);

            Assert.Single(files);
            Assert.Contains(files[0].Declarations, d => d.Name == "calctotal");
            Assert.Contains(files[0].Declarations, d => d.Name == "logmsg");
        }

        [Fact]
        public void Files_RecursivoComCiclo_NaoEstoura()
        {
            File.WriteAllText(Path.Combine(_dir, "a.asp"),
                "<% Function FA()\nEnd Function %>\n<!--#include file=\"b.asp\"-->");
            File.WriteAllText(Path.Combine(_dir, "b.asp"),
                "<% Function FB()\nEnd Function %>\n<!--#include file=\"a.asp\"-->");

            var files = Files("<!--#include file=\"a.asp\"-->", Base);

            var names = files.SelectMany(f => f.Declarations).Select(d => d.Name).ToList();
            Assert.Contains("fa", names);
            Assert.Contains("fb", names);
            // ciclo não duplica: cada arquivo uma vez
            Assert.Equal(2, files.Count);
        }

        [Fact]
        public void Files_ArquivoFaltando_Ignora()
        {
            Assert.Empty(Files("<!--#include file=\"nao-existe.asp\"-->", Base));
        }

        [Fact]
        public void Files_SemInclude_ListaVazia()
        {
            Assert.Empty(Files("<% x = 1 %>", Base));
        }

        // "virtual=" fica fora (R12: exige o mapeamento de caminhos do IIS).
        // Antes este caso era pinado por ExtractIncludes(), que só existia
        // porque o teste o chamava — a asserção agora mora na porta profunda.
        [Fact]
        public void Directives_VirtualIgnorado()
        {
            File.WriteAllText(Path.Combine(_dir, "bar.asp"), "<% Function FBar()\nEnd Function %>");
            const string src = "<!--#include virtual=\"/lib/foo.asp\"--><!--#include file=\"bar.asp\"-->";

            var d = Assert.Single(Directives(src, Base));

            Assert.Equal("bar.asp", d.IncludePath);
            // Se o virtual= entrasse, a resolução tentaria /lib/foo.asp.
            Assert.Single(Files(src, Base));
        }

        // No IIS, file= é relativo ao documento que inclui (absoluto é
        // virtual=, fora do escopo). Antes, um include enraizado era resolvido
        // e lia qualquer arquivo da máquina.
        [Fact]
        public void Files_CaminhoEnraizado_Ignorado()
        {
            var alvo = Path.Combine(_dir, "fora.asp");
            File.WriteAllText(alvo, "<% Function FFora()\nEnd Function %>");
            var src = "<!--#include file=\"" + alvo + "\"-->";

            Assert.Empty(Files(src, Base));
        }

        [Fact]
        public void Files_ArquivoAcimaDoTeto_Ignorado()
        {
            var gordo = Path.Combine(_dir, "gordo.asp");
            File.WriteAllText(gordo,
                "<% Function FGordo()\nEnd Function %>" + new string('x', 2 * 1024 * 1024));

            Assert.Empty(Files("<!--#include file=\"gordo.asp\"-->", Base));
        }

        // Cache por (path, LastWriteTime): mesmo caminho com carimbo novo é
        // relido — editar o include e voltar ao arquivo hospedeiro mostra a
        // declaração nova.
        [Fact]
        public void Files_ArquivoAlterado_AtualizaDeclaracoes()
        {
            var lib = Path.Combine(_dir, "lib.asp");
            const string src = "<!--#include file=\"lib.asp\"-->";
            File.WriteAllText(lib, "<% Function FAntes()\nEnd Function %>");

            Assert.Contains(Files(src, Base)[0].Declarations, d => d.Name == "fantes");

            File.WriteAllText(lib, "<% Function FDepois()\nEnd Function %>");
            File.SetLastWriteTimeUtc(lib, DateTime.UtcNow.AddSeconds(5)); // carimbo novo, sem depender da resolução do FS

            var depois = Files(src, Base);
            Assert.Contains(depois[0].Declarations, d => d.Name == "fdepois");
            Assert.DoesNotContain(depois[0].Declarations, d => d.Name == "fantes");
        }

        // O outro lado do mesmo contrato, pinado de propósito: carimbo igual não
        // é relido — é o preço do cache (e o que tira o disco do mouse move).
        [Fact]
        public void Files_MesmoCarimbo_NaoReleOArquivo()
        {
            var lib = Path.Combine(_dir, "lib.asp");
            const string src = "<!--#include file=\"lib.asp\"-->";
            File.WriteAllText(lib, "<% Function FOriginal()\nEnd Function %>");
            var carimbo = File.GetLastWriteTimeUtc(lib);

            Assert.Contains(Files(src, Base)[0].Declarations, d => d.Name == "foriginal");

            File.WriteAllText(lib, "<% Function FTrocada()\nEnd Function %>");
            File.SetLastWriteTimeUtc(lib, carimbo);

            Assert.Contains(Files(src, Base)[0].Declarations, d => d.Name == "foriginal");
        }

        // Directives é a vista de quem precisa AVISAR: Files só devolve o que
        // deu certo (R8), então o motivo da falha não tinha por onde sair.
        [Fact]
        public void Directives_ArquivoFaltando_ReportaNaoEncontradoEOCaminhoTentado()
        {
            const string src = "<!--#include file=\"nao-existe.asp\"-->";

            var d = Assert.Single(Directives(src, Base));

            Assert.Equal(IncludeResolver.IncludeStatus.NotFound, d.Status);
            Assert.Equal(Path.Combine(_dir, "nao-existe.asp"), d.AttemptedPath);
            Assert.Equal(0, d.DeclarationCount);
            // O span é o do token, que termina ANTES do "-->" (AspLexer.cs:69):
            // é ele que o hover usa para saber que o caret está na diretiva.
            Assert.Equal("<!--#include file=\"nao-existe.asp\"", src.Substring(d.Start, d.Length));
        }

        [Fact]
        public void Directives_CaminhoEnraizado_ReportaEnraizadoESemTentativa()
        {
            var alvo = Path.Combine(_dir, "fora.asp");
            File.WriteAllText(alvo, "<% Function FFora()\nEnd Function %>");
            var src = "<!--#include file=\"" + alvo + "\"-->";

            var d = Assert.Single(Directives(src, Base));

            Assert.Equal(IncludeResolver.IncludeStatus.Rooted, d.Status);
            Assert.Null(d.AttemptedPath);
            // O diagnóstico não afrouxou a regra: o alvo continua fora.
            Assert.Empty(Files(src, Base));
        }

        [Fact]
        public void Directives_ArquivoAcimaDoTeto_ReportaGrande()
        {
            var gordo = Path.Combine(_dir, "gordo.asp");
            File.WriteAllText(gordo,
                "<% Function FGordo()\nEnd Function %>" + new string('x', 2 * 1024 * 1024));

            var d = Assert.Single(Directives("<!--#include file=\"gordo.asp\"-->", Base));

            Assert.Equal(IncludeResolver.IncludeStatus.TooLarge, d.Status);
            Assert.Equal(gordo, d.AttemptedPath);
        }

        // Existe no diretório mas não abre (aqui, travado por outro handle):
        // para Files é o mesmo vazio de sempre, mas o aviso tem de saber
        // distinguir "não está lá" de "não consegui ler".
        [Fact]
        public void Directives_ArquivoTravado_ReportaIlegivel()
        {
            var lib = Path.Combine(_dir, "travado.asp");
            File.WriteAllText(lib, "<% Function FTravada()\nEnd Function %>");

            using (new FileStream(lib, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var d = Assert.Single(Directives("<!--#include file=\"travado.asp\"-->", Base));

                Assert.Equal(IncludeResolver.IncludeStatus.Unreadable, d.Status);
                Assert.Equal(lib, d.AttemptedPath);
            }
        }

        // A contagem é o que ESTA diretiva traz: o alvo mais os incluídos dele.
        [Fact]
        public void Directives_Resolvido_ContaAlvoEIncluidos()
        {
            File.WriteAllText(Path.Combine(_dir, "lib.asp"),
                "<% Function FA()\nEnd Function %>\n<!--#include file=\"fundo.asp\"-->");
            File.WriteAllText(Path.Combine(_dir, "fundo.asp"), "<% Sub SB()\nEnd Sub %>");

            var d = Assert.Single(Directives("<!--#include file=\"lib.asp\"-->", Base));

            Assert.Equal(IncludeResolver.IncludeStatus.Resolved, d.Status);
            Assert.Equal(Path.Combine(_dir, "lib.asp"), d.AttemptedPath);
            Assert.Equal(2, d.DeclarationCount);
        }

        // Uma entrada por diretiva escrita no arquivo (a ordem é a do texto) e
        // "virtual=" continua fora.
        [Fact]
        public void Directives_UmaPorDiretiva_ComVirtualDeFora()
        {
            const string src =
                "<!--#include virtual=\"/lib/foo.asp\"-->\r\n" +
                "<!--#include file=\"a.asp\"-->\r\n" +
                "<!--#include file=\"b.asp\"-->";

            var diag = Directives(src, Base);

            Assert.Equal(2, diag.Count);
            Assert.Equal("a.asp", diag[0].IncludePath);
            Assert.Equal("b.asp", diag[1].IncludePath);
            Assert.True(diag[1].Start > diag[0].Start);
            foreach (var d in diag)
                Assert.Contains(d.IncludePath, src.Substring(d.Start, d.Length));
        }

        [Fact]
        public void Directives_SemInclude_ListaVazia()
        {
            Assert.Empty(Directives("<% x = 1 %>", Base));
            Assert.Empty(Directives("", Base));
            Assert.Empty(IncludeResolver.Analyze("<!--#include file=\"a.asp\"-->", (string)null!).Directives);
        }

        // Sem arquivo em disco (buffer sem ITextDocument) o resultado é o vazio
        // compartilhado — e o texto hospedeiro nem chega a ser parseado.
        [Fact]
        public void Analyze_SemCaminho_DevolveOVazioCompartilhado()
        {
            var r = IncludeResolver.Analyze("<!--#include file=\"a.asp\"-->", (string)null!);

            Assert.Same(IncludeResolver.AnalyzeResult.Empty, r);
        }

        // A posição dentro do token responde pela diretiva — é a regra que o
        // Ctrl+Click usa para abrir o alvo. O token vai de "<!--#include" até
        // o começo do "-->": o último caractere responde, o fechamento não.
        [Fact]
        public void DirectiveAt_PosicaoDentroDoToken_DevolveADiretiva()
        {
            File.WriteAllText(Path.Combine(_dir, "lib.asp"), "<% Function FA()\nEnd Function %>");
            const string src = "<!--#include file=\"lib.asp\"-->";
            var parse = AspParser.Parse(src);

            var noCaminho = IncludeResolver.DirectiveAt(
                src, parse, Base, src.IndexOf("lib.asp", StringComparison.Ordinal));

            Assert.NotNull(noCaminho);
            Assert.Equal(IncludeResolver.IncludeStatus.Resolved, noCaminho.Status);
            Assert.Equal(Path.Combine(_dir, "lib.asp"), noCaminho.AttemptedPath);
        }

        [Fact]
        public void DirectiveAt_ForaDoToken_DevolveNulo()
        {
            const string src = "<p>x</p><!--#include file=\"lib.asp\"-->";
            var parse = AspParser.Parse(src);

            Assert.Null(IncludeResolver.DirectiveAt(
                src, parse, Base, src.IndexOf("<p>", StringComparison.Ordinal)));
            Assert.Null(IncludeResolver.DirectiveAt(src, parse, Base, src.Length));
        }

        [Fact]
        public void IsDirectiveAt_UltimoCaractereResponde_FechamentoNao()
        {
            const string src = "<!--#include file=\"lib.asp\"-->";
            var parse = AspParser.Parse(src);
            var token = parse.Tokens.First(t => t.Kind == TokenKind.IncludeDirective);

            Assert.True(IncludeResolver.IsDirectiveAt(parse.Tokens, token.Start));
            Assert.True(IncludeResolver.IsDirectiveAt(parse.Tokens, token.Start + token.Length - 1));
            Assert.False(IncludeResolver.IsDirectiveAt(parse.Tokens, token.Start + token.Length));
            Assert.False(IncludeResolver.IsDirectiveAt(parse.Tokens, token.Start - 1));
            Assert.False(IncludeResolver.IsDirectiveAt(null, 0));
        }

        // virtual= é token de diretiva, mas a resolução não o cobre. A
        // navegação usa IsDirectiveAt justamente para não cair na busca por
        // palavra e abrir um destino errado.
        [Fact]
        public void DirectiveAt_Virtual_NaoTemAlvoMasContinuaSendoDiretiva()
        {
            const string src = "<!--#include virtual=\"/lib.asp\"-->";
            var parse = AspParser.Parse(src);
            var pos = src.IndexOf("lib", StringComparison.Ordinal);

            Assert.True(IncludeResolver.IsDirectiveAt(parse.Tokens, pos));
            Assert.Null(IncludeResolver.DirectiveAt(src, parse, Base, pos));
        }
    }
}
