using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;

namespace AspClassic.Core.Declarations
{
    // Resolução de <!--#include file="..."> (Marco 7-lite): coleta as
    // declarações dos arquivos incluídos, recursivamente, com guarda de ciclo
    // e limite de profundidade. Só "file=" — "virtual=" exige mapeamento de
    // caminhos do IIS e fica fora (R12). Encoding: assume UTF-8/default (R9).
    public static class IncludeResolver
    {
        public sealed class IncludedFile
        {
            public IncludedFile(string path, IReadOnlyList<Declaration> declarations)
            {
                Path = path;
                Declarations = declarations;
            }

            public string Path { get; }
            public IReadOnlyList<Declaration> Declarations { get; }
        }

        public static IReadOnlyList<IncludedFile> Resolve(string text, string baseFilePath)
        {
            var result = new List<IncludedFile>();
            if (baseFilePath == null) return result;
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var baseDir = Path.GetDirectoryName(Path.GetFullPath(baseFilePath)) ?? "";
            foreach (var include in ExtractIncludes(text))
            {
                Collect(Path.GetFullPath(Path.Combine(baseDir, include)), visited, result, 0);
            }
            return result;
        }

        public static IReadOnlyList<string> ExtractIncludes(string text)
        {
            var result = new List<string>();
            if (text == null) return result;
            var parse = AspParser.Parse(text);
            foreach (var token in parse.Tokens.Where(t => t.Kind == TokenKind.IncludeDirective))
            {
                var raw = text.Substring(token.Start, token.Length);
                var m = Regex.Match(raw, @"file\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase);
                if (m.Success) result.Add(m.Groups[1].Value.Replace('/', Path.DirectorySeparatorChar));
            }
            return result;
        }

        private static void Collect(string path, HashSet<string> visited, List<IncludedFile> result, int depth)
        {
            if (depth > 8 || !visited.Add(path) || !File.Exists(path)) return;
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch
            {
                return; // arquivo ilegível: segue sem ele (R8)
            }
            var parse = AspParser.Parse(text);
            result.Add(new IncludedFile(path, FileDeclarations.CollectWithPositions(parse)));
            var dir = Path.GetDirectoryName(path) ?? "";
            foreach (var include in ExtractIncludes(text))
            {
                Collect(Path.GetFullPath(Path.Combine(dir, include)), visited, result, depth + 1);
            }
        }
    }
}
