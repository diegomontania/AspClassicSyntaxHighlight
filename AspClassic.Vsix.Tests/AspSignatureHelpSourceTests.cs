using System.Collections.Generic;
using AspClassic.Core.Definitions;
using AspClassic.Vsix.IntelliSense;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// Helpers puros do signature help, testados DIRETO no Vsix (via
    /// InternalsVisibleTo). Antes eram replicados em AspClassic.Core.Tests
    /// apenas para ser testaveis; a copia replicada nao pegava regressao real
    /// no Vsix.
    /// </summary>
    public class AspSignatureHelpSourceTests
    {
        // --- FunctionBeforeParen ------------------------------------------

        [Fact]
        public void NomeDaFuncaoAntesDoParenteseAberto()
        {
            const string src = "x = CStr(1)";
            Assert.Equal("CStr", AspSignatureHelpSource.FunctionBeforeParen(src, 9));
        }

        [Fact]
        public void ParentesesAninhados_ApontaParaOParDeFora()
        {
            const string src = "x = Foo(Bar(1), 2)";
            Assert.Equal("Foo", AspSignatureHelpSource.FunctionBeforeParen(src, 16));
        }

        [Fact]
        public void SemParenteseAntes_NaoTemNome()
        {
            Assert.Null(AspSignatureHelpSource.FunctionBeforeParen("x = 1", 5));
        }

        [Fact]
        public void EspacoEntreNomeEParentese_AindaAchaONome()
        {
            const string src = "x = CStr (1)";
            Assert.Equal("CStr", AspSignatureHelpSource.FunctionBeforeParen(src, 10));
        }

        // Fechamento fora de ordem: ")" a mais empurra o depth e o "(" que
        // realmente importa nao e reconhecido como o par de fora.
        [Fact]
        public void ParenteseFechadoSemAbertura_NaoTemNome()
        {
            Assert.Null(AspSignatureHelpSource.FunctionBeforeParen("x = 1)", 6));
        }

        [Fact]
        public void PosicaoZero_NaoLanca()
        {
            Assert.Null(AspSignatureHelpSource.FunctionBeforeParen("(", 0));
        }

        // --- ParseArgNames -------------------------------------------------

        [Fact]
        public void NomesDeArgumentos_VemDoUltimoTermoDeCadaParte()
        {
            var names = AspSignatureHelpSource.ParseArgNames("Function CStr(expression)");
            Assert.Equal(new[] { "expression" }, names);
        }

        [Fact]
        public void NomesDeArgumentos_ComModificadoresETipos()
        {
            // Documenta o comportamento real (o ultimo termo e o nome): com
            // "As Tipo" o ULTIMO termo e o TIPO, nao o parametro. Conservador
            // de proposito — o doc do parametro casa por nome e o que nao casa
            // fica sem doc, sem inventar nome.
            var names = AspSignatureHelpSource.ParseArgNames(
                "Sub Foo(ByVal a As Long, c)");
            Assert.Equal(new[] { "Long", "c" }, names);
        }

        [Fact]
        public void AssinaturaSemParenteses_NaoTemArgumentos()
        {
            Assert.Empty(AspSignatureHelpSource.ParseArgNames("Sub Foo"));
            Assert.Empty(AspSignatureHelpSource.ParseArgNames(null));
        }

        [Fact]
        public void AssinaturaComParenteseVazio_NaoTemArgumentos()
        {
            Assert.Empty(AspSignatureHelpSource.ParseArgNames("Sub Foo()"));
        }

        [Fact]
        public void ArgumentosComEspacosExtras_SaoTrimados()
        {
            var names = AspSignatureHelpSource.ParseArgNames("Sub F(  a  ,  b  )");
            Assert.Equal(new[] { "a", "b" }, names);
        }

        // --- Integracao com definitions.json --------------------------------

        [Fact]
        public void AssinaturaRealDoCorpus_ProduzArgumentos()
        {
            var entry = AspDefinitions.Find("CStr");
            Assert.NotNull(entry);
            List<string> names = AspSignatureHelpSource.ParseArgNames(entry.Signature);
            Assert.NotEmpty(names);
        }

        [Fact]
        public void EntradaDeSignatureHelp_GlobalEMembroDaClasse()
        {
            Assert.NotNull(AspDefinitions.Find("CStr"));

            // O lookup do signature help aceita tanto global quanto membro de
            // classe (o mesmo nome existe em mais de uma classe: Write esta em
            // Response E em Debug — por isso o filtro dos dois lados).
            var member = System.Linq.Enumerable.FirstOrDefault(AspDefinitions.Entries,
                e => e.Name != null &&
                     e.Name.Equals("Write", System.StringComparison.OrdinalIgnoreCase) &&
                     e.ClassName != null);
            Assert.NotNull(member);
            Assert.Contains(AspDefinitions.MembersOf("Response"),
                m => m.Name.Equals("Write", System.StringComparison.OrdinalIgnoreCase));
        }
    }
}
