using System;
using System.Collections.Concurrent;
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
    //
    // Endurecimento de 2026-10-11 (escopo ratificado, sem mudar o alcance dos
    // consumidores): caminho ENRAIZADO não é resolvido (no IIS, file= é
    // relativo ao documento que inclui — absoluto é virtual=), arquivo acima do
    // teto de bytes é ignorado, e o texto lido — declarações e os includes dele
    // — fica em cache por (path, LastWriteTime): antes, cada movimento do mouse
    // com Ctrl relia e reparseava todos os incluídos.
    public static class IncludeResolver
    {
        // Include de ASP é texto de script: 1 MB é folgado e evita que um
        // arquivo enorme (log, dump) entre no caminho do mouse move.
        private const long TamanhoMaximoDoArquivo = 1024 * 1024;
        private const int ProfundidadeMaxima = 8;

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

        private sealed class Entrada
        {
            public Entrada(DateTime escrito, IReadOnlyList<Declaration> declaracoes, IReadOnlyList<string> includes)
            {
                Escrito = escrito;
                Declaracoes = declaracoes;
                Includes = includes;
            }

            public DateTime Escrito { get; }
            public IReadOnlyList<Declaration> Declaracoes { get; }
            public IReadOnlyList<string> Includes { get; }
        }

        private static readonly ConcurrentDictionary<string, Entrada> Cache =
            new ConcurrentDictionary<string, Entrada>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyList<IncludedFile> Resolve(string text, string baseFilePath)
        {
            var result = new List<IncludedFile>();
            if (baseFilePath == null) return result;
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var baseDir = Path.GetDirectoryName(Path.GetFullPath(baseFilePath)) ?? "";
            foreach (var include in ExtractIncludes(text))
            {
                if (Combinar(baseDir, include, out var caminho))
                    Collect(caminho, visited, result, 0);
            }
            return result;
        }

        public static IReadOnlyList<string> ExtractIncludes(string text)
        {
            if (text == null) return new List<string>();
            return ExtrairIncludes(text, AspParser.Parse(text));
        }

        private static IReadOnlyList<string> ExtrairIncludes(string text, ParseResult parse)
        {
            var result = new List<string>();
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
            if (depth > ProfundidadeMaxima || !visited.Add(path)) return;
            var entrada = Ler(path);
            if (entrada == null) return; // ausente, ilegível ou grande demais: segue sem ele (R8)
            result.Add(new IncludedFile(path, entrada.Declaracoes));
            var dir = Path.GetDirectoryName(path) ?? "";
            foreach (var include in entrada.Includes)
            {
                if (Combinar(dir, include, out var caminho))
                    Collect(caminho, visited, result, depth + 1);
            }
        }

        // Uma leitura por (path, carimbo): o cache guarda o que o arquivo
        // declara E os includes dele, para não voltar ao disco.
        private static Entrada Ler(string path)
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;

            long tamanho;
            DateTime escrito;
            try
            {
                tamanho = info.Length;
                escrito = info.LastWriteTimeUtc;
            }
            catch (IOException) { return null; }              // sumiu entre Exists e Length
            catch (UnauthorizedAccessException) { return null; }

            if (tamanho > TamanhoMaximoDoArquivo) return null;
            if (Cache.TryGetValue(path, out var emCache) && emCache.Escrito == escrito) return emCache;

            string texto;
            try
            {
                texto = File.ReadAllText(path);
            }
            catch
            {
                return null; // arquivo ilegível: segue sem ele (R8)
            }

            var parse = AspParser.Parse(texto);
            var entrada = new Entrada(escrito, FileDeclarations.CollectWithPositions(parse), ExtrairIncludes(texto, parse));
            Cache[path] = entrada;
            return entrada;
        }

        // No IIS, file= é relativo ao documento que inclui (absoluto é
        // virtual=): caminho enraizado não é resolvido — antes, um
        // file="C:\..." lia qualquer arquivo da máquina.
        private static bool Combinar(string dir, string include, out string caminho)
        {
            caminho = null;
            if (string.IsNullOrWhiteSpace(include) || Path.IsPathRooted(include)) return false;
            try
            {
                caminho = Path.GetFullPath(Path.Combine(dir, include));
            }
            catch (ArgumentException) { return false; }        // caractere inválido no caminho
            catch (NotSupportedException) { return false; }    // formato de caminho não suportado
            catch (PathTooLongException) { return false; }
            return true;
        }
    }
}
