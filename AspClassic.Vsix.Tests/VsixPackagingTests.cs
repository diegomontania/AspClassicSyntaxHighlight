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

        /// <summary>
        /// O par Icon/License repete a armadilha do .pdb por outro caminho: o manifesto
        /// aponta para um caminho DENTRO do container, e quem põe o arquivo lá é o csproj.
        /// Se os dois lados divergirem, o build passa limpo e o VS mostra ícone quebrado e
        /// licença vazia — nada no build reclama. Este teste amarra os dois lados.
        /// </summary>
        [Fact]
        public void IconeELicenca_DoManifesto_ApontamParaOsCaminhosQueOCsprojEmpacota()
        {
            var manifesto = LerArquivo("AspClassic.Vsix", "source.extension.vsixmanifest");
            var csproj = LerCsproj();

            // Separador não é contrato (o container normaliza); o caminho é.
            Assert.Equal("Resources/Icon.png", Normalizar(ValorDoElemento(manifesto, "Icon")));
            Assert.Equal("License.txt", Normalizar(ValorDoElemento(manifesto, "License")));

            Assert.Matches(
                @"<Content\s+Include=""Resources\\Icon\.png"">\s*<IncludeInVSIX>true</IncludeInVSIX>",
                csproj);

            // License.txt NÃO é cópia: é o LICENSE da raiz ligado para dentro do projeto.
            // Duas cópias do mesmo texto é o que dessincroniza na primeira edição — e a
            // que fica no container é a que ninguém lê no dia a dia.
            //
            // O <TargetPath> é a parte que carrega o nome, e é contraintuitivo: %(Link)
            // só alimenta o DIRETÓRIO no container (Microsoft.VsSDK.targets usa
            // GetDirectoryName(Link)); sem TargetPath a entrada sai como "LICENSE" e o
            // build Release morre em VSSDK1310 — "license ... missing from the file list
            // or it will not be in the expected location (License.txt)". Medido.
            Assert.Matches(
                @"<Content\s+Include=""\.\.\\LICENSE"">\s*<Link>License\.txt</Link>\s*<TargetPath>License\.txt</TargetPath>\s*<IncludeInVSIX>true</IncludeInVSIX>",
                csproj);
        }

        /// <summary>
        /// Guarda contra o <c>Link</c> apontar para um arquivo que não existe mais: o
        /// csproj não valida o caminho de um item ligado, então apagar o LICENSE da raiz
        /// quebraria só o container (e só em Release).
        /// </summary>
        [Fact]
        public void LicencaDaRaiz_EhMITPrimaria()
        {
            var licenca = LerArquivo("LICENSE");

            Assert.StartsWith("MIT License", licenca);
            Assert.Contains("Copyright (c) 2026 diegomontania", licenca);
            Assert.Contains("THE SOFTWARE IS PROVIDED \"AS IS\"", licenca);
        }

        /// <summary>
        /// O <c>Publisher</c> do manifesto é o campo "Author" do designer do VSIX, e o
        /// Marketplace compara essa string com o display name do publisher da conta
        /// antes de aceitar o upload. Se diferirem, ele recusa com "Publisher display
        /// name (...) in Marketplace and Author name (...) in the extension need to be
        /// the same to publish the extension" — e nada no build avisa, só a publicação.
        /// A string abaixo é o display name do publisher onde a extensão é publicada:
        /// mudar um lado sem o outro quebra na hora de publicar, não na de compilar.
        /// </summary>
        [Fact]
        public void AuthorDoManifesto_EhODisplayNameDoPublisherNoMarketplace()
        {
            var manifesto = LerArquivo("AspClassic.Vsix", "source.extension.vsixmanifest");

            var m = Regex.Match(manifesto, @"<Identity\b[^>]*\bPublisher=""([^""]*)""");
            Assert.True(m.Success, "atributo Publisher não encontrado no <Identity> do manifesto");
            Assert.Equal("Asp Classic Syntax Highlight", m.Groups[1].Value);
        }

        /// <summary>
        /// 90x90 é a medida que o Extension Manager espera; um PNG de outro tamanho é
        /// aceito no build e aparece deformado (ou some) na UI.
        /// </summary>
        [Fact]
        public void Icone_EhPng90x90()
        {
            var caminho = CaminhoAbsoluto("AspClassic.Vsix", "Resources", "Icon.png");
            Assert.True(File.Exists(caminho), $"ícone não encontrado: {caminho}");

            using (var imagem = System.Drawing.Image.FromFile(caminho))
            {
                Assert.Equal(90, imagem.Width);
                Assert.Equal(90, imagem.Height);
                Assert.Equal(System.Drawing.Imaging.ImageFormat.Png.Guid, imagem.RawFormat.Guid);
            }
        }

        private static string ValorDoElemento(string xml, string elemento)
        {
            var m = Regex.Match(xml, "<" + elemento + @"\s*>(.*?)</" + elemento + ">", RegexOptions.Singleline);
            Assert.True(m.Success, $"elemento <{elemento}> não encontrado no manifesto");
            return m.Groups[1].Value.Trim();
        }

        private static string Normalizar(string caminho) => caminho.Replace('\\', '/');

        private static string LerCsproj() => LerArquivo("AspClassic.Vsix", "AspClassic.Vsix.csproj");

        private static string LerArquivo(params string[] partes)
        {
            var caminho = CaminhoAbsoluto(partes);
            Assert.True(File.Exists(caminho), $"arquivo não encontrado: {caminho}");
            return File.ReadAllText(caminho);
        }

        private static string CaminhoAbsoluto(params string[] partes)
        {
            var caminho = RaizDoRepo();
            foreach (var parte in partes)
                caminho = Path.Combine(caminho, parte);
            return caminho;
        }

        private static string RaizDoRepo()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AspClassic.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, $"AspClassic.slnx não encontrado subindo de {AppContext.BaseDirectory}");
            return dir!.FullName;
        }
    }
}
