using System;
using System.IO;
using AspClassic.Core.Declarations;
using AspClassic.Vsix.IntelliSense;
using Xunit;
// O tipo é aninhado (IncludeResolver.IncludeDiagnostic, igual ao IncludedFile):
// o alias só evita repetir o qualificador em cada linha do teste.
using IncludeDiagnostic = AspClassic.Core.Declarations.IncludeResolver.IncludeDiagnostic;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// O aviso de include (Marco 7, opção C): o cursor sobre a diretiva diz se
    /// ela resolveu, para onde e — quando não resolveu — por quê. O provider
    /// precisa de sessão de editor (só se cobre em integração), então o que se
    /// pina aqui são as duas peças puras: quem responde (IncludeAt) e o que ele
    /// diz (FormatInclude), alimentadas pelo Diagnose sobre arquivos de verdade.
    ///
    /// Superfície escolhida é o hover, e não squiggle: muitas diretivas só
    /// resolvem no servidor, então marcar todas seria pintar a tela de vermelho por um dado que só o IIS tem.
    /// </summary>
    public class AspQuickInfoIncludeTests : IDisposable
    {
        private readonly string _dir;

        public AspQuickInfoIncludeTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "asp-include-hover-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        private string Base => Path.Combine(_dir, "main.asp");

        private static IncludeDiagnostic Diag(string include, string tentado,
            IncludeResolver.IncludeStatus status, int start, int length, int declaracoes = 0)
        {
            return new IncludeDiagnostic(include, tentado, status, declaracoes, start, length);
        }

        // O token vai de "<!--#include" até o começo do "-->": o caret em cima
        // do caminho responde, o de depois do fechamento não.
        [Theory]
        [InlineData(9, false)]   // antes do token
        [InlineData(10, true)]   // primeiro caractere
        [InlineData(20, true)]   // no meio, dentro do file="..."
        [InlineData(27, true)]   // último caractere do token
        [InlineData(28, false)]  // fim: já é o "-->"
        public void IncludeAt_RespondeSoDentroDoToken(int pos, bool esperado)
        {
            var diag = new[] { Diag("lib.asp", @"C:\x\lib.asp", IncludeResolver.IncludeStatus.NotFound, 10, 18) };

            var achada = AspQuickInfoSource.IncludeAt(diag, pos);

            Assert.Equal(esperado, achada != null);
        }

        [Fact]
        public void IncludeAt_ForaDeQualquerDiretiva_NaoResponde()
        {
            // Sem diretiva nenhuma e com lista nula (buffer sem arquivo em
            // disco): o hover tem de cair no comportamento de palavra.
            Assert.Null(AspQuickInfoSource.IncludeAt(Array.Empty<IncludeDiagnostic>(), 5));
            Assert.Null(AspQuickInfoSource.IncludeAt(null, 5));
        }

        [Fact]
        public void IncludeAt_ComDuasDiretivas_RespondeAQueEstaSobOCaret()
        {
            var diag = new[]
            {
                Diag("a.asp", null, IncludeResolver.IncludeStatus.NotFound, 0, 10),
                Diag("b.asp", null, IncludeResolver.IncludeStatus.NotFound, 20, 10)
            };

            Assert.Equal("a.asp", AspQuickInfoSource.IncludeAt(diag, 5).IncludePath);
            Assert.Equal("b.asp", AspQuickInfoSource.IncludeAt(diag, 25).IncludePath);
            Assert.Null(AspQuickInfoSource.IncludeAt(diag, 15));
        }

        [Fact]
        public void Texto_NaoEncontrado_DizOCaminhoTentadoEARegraDoIis()
        {
            var texto = AspQuickInfoSource.FormatInclude(
                Diag("lib.asp", @"C:\site\sub\lib.asp", IncludeResolver.IncludeStatus.NotFound, 0, 10));

            Assert.Contains("não encontrado", texto);
            // O valor do aviso é o caminho TENTADO: é ele que mostra a
            // diferença entre onde a extensão procurou e onde o arquivo está.
            Assert.Contains(@"C:\site\sub\lib.asp", texto);
            Assert.Contains("file= é relativo à pasta deste arquivo", texto);
        }

        [Fact]
        public void Texto_Enraizado_ExplicaQueAbsolutoEVirtual()
        {
            var texto = AspQuickInfoSource.FormatInclude(
                Diag(@"C:\fora\lib.asp", null, IncludeResolver.IncludeStatus.Rooted, 0, 10));

            Assert.Contains("absoluto", texto);
            Assert.Contains(@"C:\fora\lib.asp", texto);
            Assert.Contains("virtual=", texto);
        }

        [Fact]
        public void Texto_AcimaDoTeto_EEmIlegivel_DizemOCaminhoDoAlvo()
        {
            var gordo = AspQuickInfoSource.FormatInclude(
                Diag("gordo.asp", @"C:\site\gordo.asp", IncludeResolver.IncludeStatus.TooLarge, 0, 10));
            Assert.Contains("1 MB", gordo);
            Assert.Contains(@"C:\site\gordo.asp", gordo);

            var travado = AspQuickInfoSource.FormatInclude(
                Diag("travado.asp", @"C:\site\travado.asp", IncludeResolver.IncludeStatus.Unreadable, 0, 10));
            Assert.Contains("ilegível", travado);
            Assert.Contains(@"C:\site\travado.asp", travado);
        }

        [Theory]
        [InlineData(0, "Nenhuma definição")]
        [InlineData(1, "1 definição")]
        [InlineData(7, "7 definições")]
        public void Texto_Resolvido_DizParaOndeEOQueTrouxe(int declaracoes, string esperado)
        {
            var texto = AspQuickInfoSource.FormatInclude(Diag("lib.asp", @"C:\site\lib.asp",
                IncludeResolver.IncludeStatus.Resolved, 0, 10, declaracoes));

            Assert.Contains(@"C:\site\lib.asp", texto);
            Assert.Contains(esperado, texto);
            // O caminho do include não parece clicável: o hover ensina o atalho.
            Assert.Contains("Ctrl+Click", texto);
        }

        // Fim a fim no que é testável por dentro: texto real -> Diagnose ->
        // seleção pelo caret -> texto do hover.
        [Fact]
        public void HoverSobreIncludeQueResolve_MostraOCaminhoEAsDefinicoes()
        {
            File.WriteAllText(Path.Combine(_dir, "lib.asp"),
                "<% Function CalcTotal(x)\nEnd Function\nSub LogMsg(m)\nEnd Sub %>");
            const string src = "<p>topo</p>\r\n<!--#include file=\"lib.asp\"-->\r\n";

            var diag = IncludeResolver.Analyze(src, Base).Directives;
            var achada = AspQuickInfoSource.IncludeAt(diag, src.IndexOf("lib.asp", StringComparison.Ordinal));

            Assert.NotNull(achada);
            var texto = AspQuickInfoSource.FormatInclude(achada);
            Assert.Contains(Path.Combine(_dir, "lib.asp"), texto);
            Assert.Contains("2 definições", texto);

            // Fora da diretiva o hover volta a ser o de palavra.
            Assert.Null(AspQuickInfoSource.IncludeAt(diag, src.IndexOf("topo", StringComparison.Ordinal)));
        }

        [Fact]
        public void HoverSobreIncludeQueNaoResolve_DizOndeProcurou()
        {
            const string src = "<!--#include file=\"sub\\nao-existe.inc\"-->";

            var diag = IncludeResolver.Analyze(src, Base).Directives;
            var achada = AspQuickInfoSource.IncludeAt(diag, src.IndexOf("nao-existe", StringComparison.Ordinal));

            Assert.NotNull(achada);
            var texto = AspQuickInfoSource.FormatInclude(achada);
            Assert.Contains("não encontrado", texto);
            Assert.Contains(Path.Combine(_dir, "sub", "nao-existe.inc"), texto);
        }

        // Por que este caso mora no net48: Path.IsPathRooted LANÇA
        // ArgumentException em .NET Framework quando o caminho tem caractere
        // inválido (no .NET 5+ ele não lança). O VSIX roda em net48, então se a
        // pergunta "é enraizado?" for feita fora do try, a exceção sobe e o
        // hover morre mudo — exatamente o defeito que Analyze veio remover.
        [Fact]
        public void Analyze_CaminhoComCaractereInvalido_ReportaEmVezDeEstourar()
        {
            const string src = "<!--#include file=\"a|b.asp\"-->";

            var d = Assert.Single(IncludeResolver.Analyze(src, Base).Directives);

            Assert.Equal(IncludeResolver.IncludeStatus.InvalidPath, d.Status);
        }
    }
}
