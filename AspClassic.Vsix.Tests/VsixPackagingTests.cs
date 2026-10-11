using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// Pina as decisões de empacotamento do VSIX que não são óbvias pelo csproj
    /// lido de cima a baixo — cada uma delas já foi motivo de um build quebrado
    /// ou de uma tentativa de "arrumação" que estragava outra coisa:
    ///
    /// 1. O .pdb do AspClassic.Core NÃO pode entrar no container, e o caminho
    ///    correto para tirá-lo é remover o item já montado, não SuppressFromVsix:
    ///    CreateVsixSourceItemFromReferences roda com
    ///    CreateVsixSourceItemsFromReferenceIgnoreFileExtension=true (default do
    ///    VSSDK), então a supressão casa pelo nome do assembly SEM extensão e
    ///    "AspClassic.Core.pdb" suprime junto o AspClassic.Core.dll — a extensão
    ///    fica sem o assembly que ela carrega em runtime.
    /// 2. CopyOutputSymbolsToOutputDirectory=true é o que põe os símbolos das
    ///    referências ao lado dos binários, e é disso que o F5 (devenv /rootsuffix
    ///    Exp) vive. Desligá-la também resolve o .pdb no container, mas troca
    ///    depuração por cosmética de pacote — se alguém for tentado, este teste
    ///    explica o preço antes.
    ///
    /// O teste lê o csproj como texto: o alvo do comportamento é um build do
    /// VSSDK, que não roda dentro do xunit. O que dá para pinar aqui é o contrato
    /// do arquivo; a verificação do container em si é feita no build Release
    /// (listar o .vsix e conferir AspClassic.Core.dll presente e .pdb ausente).
    /// </summary>
    public class VsixPackagingTests
    {
        [Fact]
        public void SimboloDeReferencia_SaiDoContainerSemLevarOAssemblyJunto()
        {
            var csproj = LerCsproj();

            Assert.Matches(@"<Target\s+Name=""[^""]+""\s+AfterTargets=""GetVsixSourceItems""", csproj);
            Assert.Matches(@"<VSIXSourceItem\s+Remove=""@\(VSIXSourceItem\)""[^>]*AspClassic\.Core\.pdb", csproj);

            // A armadilha: casaria pelo nome sem extensão e derrubaria o .dll.
            // (O elemento, não a palavra: o comentário do csproj cita o nome ao
            // explicar por que este caminho não serve.)
            Assert.DoesNotMatch(@"<SuppressFromVsix", csproj);
        }

        [Fact]
        public void SimbolosAoLadoDosBinarios_SaoOsQueOF5Usa()
        {
            var csproj = LerCsproj();

            Assert.Matches(@"<CopyOutputSymbolsToOutputDirectory>true</CopyOutputSymbolsToOutputDirectory>", csproj);

            // O filtro do VSSDK para os símbolos DESTE projeto continua valendo (e
            // continua não cobrindo os de ProjectReference — é por isso que o alvo
            // acima existe).
            Assert.Matches(@"<IncludeDebugSymbolsInVSIXContainer>false</IncludeDebugSymbolsInVSIXContainer>", csproj);
        }

        private static string LerCsproj()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AspClassic.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, $"AspClassic.slnx não encontrado subindo de {AppContext.BaseDirectory}");
            var caminho = Path.Combine(dir!.FullName, "AspClassic.Vsix", "AspClassic.Vsix.csproj");
            Assert.True(File.Exists(caminho), $"csproj do Vsix não encontrado: {caminho}");
            return File.ReadAllText(caminho);
        }
    }
}
