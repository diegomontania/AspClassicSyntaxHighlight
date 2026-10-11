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

        // Estado de UMA diretiva escrita no arquivo hospedeiro (o include que
        // está dentro de um incluído não entra: o hover responde pelo arquivo
        // aberto). Existe porque Resolve() engole o motivo da falha (R8) — sem
        // o motivo o hover não tem o que dizer, e no legado medido 185 de 193
        // diretivas não resolvem.
        public enum IncludeStatus
        {
            Resolved,
            NotFound,     // não existe no disco
            Rooted,       // caminho absoluto: recusado (no IIS, absoluto é virtual=)
            InvalidPath,  // vazio, caractere inválido ou caminho longo demais
            TooLarge,     // acima do teto de bytes
            Unreadable    // existe mas não pôde ser lido
        }

        public sealed class IncludeDiagnostic
        {
            public IncludeDiagnostic(string includePath, string attemptedPath, IncludeStatus status,
                int declarationCount, int start, int length)
            {
                IncludePath = includePath;
                AttemptedPath = attemptedPath;
                Status = status;
                DeclarationCount = declarationCount;
                Start = start;
                Length = length;
            }

            /// <summary>Como está escrito no file="..." (separador do SO).</summary>
            public string IncludePath { get; }

            /// <summary>Combinado com a pasta do hospedeiro; null quando não é relativo.</summary>
            public string AttemptedPath { get; }

            public IncludeStatus Status { get; }

            /// <summary>Declarações do alvo mais as dos incluídos dele; só quando Resolved.</summary>
            public int DeclarationCount { get; }

            /// <summary>Span do token IncludeDirective no texto hospedeiro.</summary>
            public int Start { get; }

            public int Length { get; }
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

        // Diagnóstico por diretiva do arquivo hospedeiro: Resolve() só devolve
        // o que deu certo, então quem quer AVISAR precisa desta porta. Não muda
        // o comportamento de Resolve() (mesmo Combinar, mesmo Ler com cache).
        public static IReadOnlyList<IncludeDiagnostic> Diagnose(string text, string baseFilePath)
        {
            var result = new List<IncludeDiagnostic>();
            if (text == null || baseFilePath == null) return result;
            var baseDir = Path.GetDirectoryName(Path.GetFullPath(baseFilePath)) ?? "";
            foreach (var diretiva in ExtrairDiretivas(text, AspParser.Parse(text)))
                result.Add(Diagnosticar(baseDir, diretiva));
            return result;
        }

        private static IncludeDiagnostic Diagnosticar(string dir, Diretiva diretiva)
        {
            if (!Combinar(dir, diretiva.Caminho, out var caminho))
                return new IncludeDiagnostic(diretiva.Caminho, null,
                    Enraizado(diretiva.Caminho) ? IncludeStatus.Rooted : IncludeStatus.InvalidPath,
                    0, diretiva.Start, diretiva.Length);

            if (Ler(caminho, out var motivo) == null)
                return new IncludeDiagnostic(diretiva.Caminho, caminho, StatusDe(motivo),
                    0, diretiva.Start, diretiva.Length);

            // Mesma coleta do Resolve, com visitados próprios: a contagem é o
            // que ESTA diretiva traz (o alvo e os incluídos dele).
            var lista = new List<IncludedFile>();
            Collect(caminho, new HashSet<string>(StringComparer.OrdinalIgnoreCase), lista, 0);
            return new IncludeDiagnostic(diretiva.Caminho, caminho, IncludeStatus.Resolved,
                lista.Sum(f => f.Declarations.Count), diretiva.Start, diretiva.Length);
        }

        // No .NET Framework IsPathRooted lança com caractere inválido no
        // caminho; o Combinar já protege, aqui é a mesma pergunta só para
        // escolher o motivo.
        private static bool Enraizado(string include)
        {
            try { return Path.IsPathRooted(include); }
            catch (ArgumentException) { return false; }
        }

        private static IncludeStatus StatusDe(Leitura motivo)
        {
            switch (motivo)
            {
                case Leitura.Grande: return IncludeStatus.TooLarge;
                case Leitura.Ilegivel: return IncludeStatus.Unreadable;
                default: return IncludeStatus.NotFound;
            }
        }

        public static IReadOnlyList<string> ExtractIncludes(string text)
        {
            if (text == null) return new List<string>();
            return ExtrairDiretivas(text, AspParser.Parse(text)).Select(d => d.Caminho).ToList();
        }

        private sealed class Diretiva
        {
            public Diretiva(string caminho, int start, int length)
            {
                Caminho = caminho;
                Start = start;
                Length = length;
            }

            public string Caminho { get; }
            public int Start { get; }
            public int Length { get; }
        }

        private static IReadOnlyList<Diretiva> ExtrairDiretivas(string text, ParseResult parse)
        {
            var result = new List<Diretiva>();
            foreach (var token in parse.Tokens.Where(t => t.Kind == TokenKind.IncludeDirective))
            {
                var raw = text.Substring(token.Start, token.Length);
                var m = Regex.Match(raw, @"file\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase);
                if (m.Success)
                    result.Add(new Diretiva(
                        m.Groups[1].Value.Replace('/', Path.DirectorySeparatorChar),
                        token.Start, token.Length));
            }
            return result;
        }

        private static void Collect(string path, HashSet<string> visited, List<IncludedFile> result, int depth)
        {
            if (depth > ProfundidadeMaxima || !visited.Add(path)) return;
            var entrada = Ler(path, out _);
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
        // declara E os includes dele, para não voltar ao disco. O motivo da
        // falha sai por out porque o hover precisa dizer qual foi (ausente,
        // grande, ilegível) — e nos três casos o resultado é o mesmo null.
        private static Entrada Ler(string path, out Leitura motivo)
        {
            motivo = Leitura.Ausente;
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
            catch (UnauthorizedAccessException) { motivo = Leitura.Ilegivel; return null; }

            if (tamanho > TamanhoMaximoDoArquivo) { motivo = Leitura.Grande; return null; }
            if (Cache.TryGetValue(path, out var emCache) && emCache.Escrito == escrito)
            {
                motivo = Leitura.Ok;
                return emCache;
            }

            string texto;
            try
            {
                texto = File.ReadAllText(path);
            }
            catch
            {
                motivo = Leitura.Ilegivel; // arquivo ilegível: segue sem ele (R8)
                return null;
            }

            var parse = AspParser.Parse(texto);
            var entrada = new Entrada(escrito, FileDeclarations.CollectWithPositions(parse),
                ExtrairDiretivas(texto, parse).Select(d => d.Caminho).ToList());
            Cache[path] = entrada;
            motivo = Leitura.Ok;
            return entrada;
        }

        private enum Leitura { Ok, Ausente, Grande, Ilegivel }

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
