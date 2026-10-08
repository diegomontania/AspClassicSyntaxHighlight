using AspClassic.Core.Model;
using Xunit;

namespace AspClassic.Core.Tests
{
    // Golden files: uma linha por região, formato "Kind linhaInicio-linhaFim".
    // Encoding fixo por arquivo quando entrar corpus real (ANSI-1252 varia no legado; seção 9 do plano).
    public class CorpusTests
    {
        public static IEnumerable<object[]> CorpusFiles()
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "Corpus");
            foreach (var asp in Directory.GetFiles(dir, "*.asp"))
                yield return new object[] { Path.GetFileNameWithoutExtension(asp) };
        }

        [Theory]
        [MemberData(nameof(CorpusFiles))]
        public void Corpus_Golden(string name)
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "Corpus");
            var src = File.ReadAllText(Path.Combine(dir, name + ".asp"));
            var result = AspParser.Parse(src);
            var expected = ReadGolden(Path.Combine(dir, name + ".golden"));
            var actual = result.Regions
                .OrderBy(r => r.Start).ThenBy(r => r.End)
                .Select(r => $"{r.Kind} {r.StartLine}-{r.EndLine}")
                .ToList();
            Assert.Equal(expected, actual);
        }

        private static List<string> ReadGolden(string path)
        {
            return File.ReadAllLines(path)
                .Select(l => l.Trim())
                .Where(l => l.Length > 0 && !l.StartsWith("#"))
                .ToList();
        }
    }
}
