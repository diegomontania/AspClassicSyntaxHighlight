using System.Diagnostics;
using Xunit;

namespace AspClassic.Core.Tests
{
    // Candidato 9 da revisão: o conversor vive fora da solução e a regeneração do
    // definitions.json não fazia parte de nenhum fluxo — o json podia drifta da
    // fonte (Definitions/src/*.asp + keywords/operators.json) em silêncio.
    // Aqui o drift vira falha nomeada: roda o conversor de verdade sobre a fonte
    // e compara com o json versionado.
    public class DefinitionsSyncTests
    {
        [Fact]
        public void Definitions_Json_Esta_Sincronizado_Com_A_Fonte()
        {
            var root = FindRepoRoot();
            var converter = Path.Combine(root, "tools", "DefinitionsConverter", "DefinitionsConverter.csproj");
            var srcDir = Path.Combine(root, "AspClassic.Core", "Definitions", "src");
            var committed = Path.Combine(root, "AspClassic.Core", "Definitions", "definitions.json");

            Assert.True(File.Exists(converter), $"conversor não encontrado: {converter}");
            Assert.True(Directory.Exists(srcDir), $"fonte das definições não encontrada: {srcDir}");

            var generated = Path.Combine(Path.GetTempPath(), "aspclassic-defs-sync-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                RunConverter(converter, srcDir, generated);
                var expected = Normalize(File.ReadAllText(generated));
                var actual = Normalize(File.ReadAllText(committed));
                if (expected != actual)
                {
                    Assert.Fail(
                        "definitions.json está fora de sincronia com Definitions/src.\n" +
                        "Regenere com:\n" +
                        $"  dotnet run --project tools/DefinitionsConverter -- AspClassic.Core/Definitions/src AspClassic.Core/Definitions/definitions.json\n" +
                        FirstDifference(expected, actual));
                }
            }
            finally
            {
                if (File.Exists(generated)) File.Delete(generated);
            }
        }

        private static void RunConverter(string converter, string srcDir, string outPath)
        {
            var psi = new ProcessStartInfo("dotnet")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            psi.ArgumentList.Add("run");
            psi.ArgumentList.Add("--project");
            psi.ArgumentList.Add(converter);
            psi.ArgumentList.Add("--");
            psi.ArgumentList.Add(srcDir);
            psi.ArgumentList.Add(outPath);

            using var p = Process.Start(psi)!;
            var stdout = p.StandardOutput.ReadToEnd();
            var stderr = p.StandardError.ReadToEnd();
            Assert.True(p.WaitForExit(300_000), "conversor não terminou em 5 minutos");
            Assert.True(p.ExitCode == 0, $"conversor falhou (exit {p.ExitCode})\n{stdout}\n{stderr}");
            Assert.True(File.Exists(outPath), $"conversor não escreveu {outPath}\n{stdout}\n{stderr}");
        }

        // Compara conteúdo, não bytes de fim de linha: o json versionado vive com
        // CRLF no disco e LF no git; regenerar em outra plataforma não é drift.
        private static string Normalize(string text) => text.Replace("\r\n", "\n");

        private static string FirstDifference(string expected, string actual)
        {
            var e = expected.Split('\n');
            var a = actual.Split('\n');
            for (int i = 0; i < Math.Min(e.Length, a.Length); i++)
                if (e[i] != a[i])
                    return $"linha {i + 1}:\n  esperado: {e[i].Trim()}\n  no json:  {a[i].Trim()}";
            return $"tamanho difere: esperado {e.Length} linhas, json tem {a.Length} linhas";
        }

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AspClassic.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, $"AspClassic.slnx não encontrado subindo de {AppContext.BaseDirectory}");
            return dir!.FullName;
        }
    }
}
