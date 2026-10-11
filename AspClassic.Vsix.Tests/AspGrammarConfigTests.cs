using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// asp.configuration.json é a única fonte de colapso de #Region/#End Region
    /// (o AspOutliningTagger nativo não tem BlockKind para a diretiva — pinado
    /// em StructureBuilderTests.DiretivaRegion_NaoViraRegiaoNativa). Se um dia
    /// este arquivo passar a declarar marcador do que o tagger já cobre
    /// (Sub/Function/Class/Property/If/For...), os dois passam a desenhar a
    /// mesma dobra e alguém precisa decidir quem fica — é o que este teste
    /// impede de entrar em silêncio.
    ///
    /// Sem System.Text.Json: o projeto de teste é net48 e não referencia o
    /// pacote. O arquivo é nosso e pequeno; a leitura por regex é suficiente.
    /// </summary>
    public class AspGrammarConfigTests
    {
        [Fact]
        public void MarcadoresDeColapso_CobremSoADiretivaRegion()
        {
            var (start, end) = MarcadoresDeColapso();

            Assert.Matches(start, "  #Region Um");
            Assert.Matches(start, "#Region");
            Assert.Matches(end, "  #End Region");

            foreach (var linha in new[] { "Sub A()", "Function B()", "Class C", "Property Get P",
                                          "If x Then", "For i = 0 To 9", "Do While x", "Select Case n" })
                Assert.DoesNotMatch(start, linha);

            foreach (var linha in new[] { "End Sub", "End Function", "End Class", "End If",
                                          "Next", "Loop", "End Select" })
                Assert.DoesNotMatch(end, linha);
        }

        // O comentário de linha é o apóstrofo do VBScript, e é o ÚNICO declarado:
        // VBScript não tem comentário de bloco, e o HTML de um arquivo .asp herda
        // o comentário da gramática base (esta configuração não define pattern de
        // <!-- -->, ao contrário do que a dívida 8 supunha).
        [Fact]
        public void ComentarioDeLinha_EhOApostrofoESoEle()
        {
            var configuracao = LerConfiguracao();

            Assert.Equal("'", ValorDe(configuracao, "lineComment"));
            Assert.DoesNotContain("blockComment", configuracao);
        }

        private static (Regex start, Regex end) MarcadoresDeColapso()
        {
            var configuracao = LerConfiguracao();
            return (
                new Regex(ValorDe(configuracao, "start"), RegexOptions.IgnoreCase),
                new Regex(ValorDe(configuracao, "end"), RegexOptions.IgnoreCase));
        }

        private static string LerConfiguracao() => File.ReadAllText(CaminhoDaConfiguracao());

        // Valor de uma chave string do json, já desescapado: o arquivo guarda a
        // regex escapada ("^\\s*#Region\\b") e o Regex do .NET quer "^\\s*#Region\\b".
        private static string ValorDe(string configuracao, string chave)
        {
            var m = Regex.Match(configuracao, "\"" + chave + "\":\\s*\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"");
            Assert.True(m.Success, $"chave '{chave}' não encontrada em asp.configuration.json");
            return Regex.Unescape(m.Groups["v"].Value);
        }

        private static string CaminhoDaConfiguracao()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AspClassic.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, $"AspClassic.slnx não encontrado subindo de {AppContext.BaseDirectory}");
            var caminho = Path.Combine(dir!.FullName, "AspClassic.Vsix", "Grammars", "asp.configuration.json");
            Assert.True(File.Exists(caminho), $"configuração de linguagem não encontrada: {caminho}");
            return caminho;
        }
    }
}
