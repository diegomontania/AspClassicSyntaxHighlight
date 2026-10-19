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
        // aberto). Existe porque Analyze().Files engole o motivo da falha (R8) — sem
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

        // Uma análise, duas vistas. O que Resolve e Diagnose devolviam separado
        // sai da MESMA passada: mesmo parse do texto hospedeiro, mesma
        // combinação de caminho por diretiva. Antes eram duas portas que
        // parseavam o texto cada uma — medido em um arquivo de 9.079
        // linhas: 37,9 ms por parse e 70,4 ms de redundância por edição.
        public sealed class AnalyzeResult
        {
            internal AnalyzeResult(IReadOnlyList<IncludedFile> files,
                IReadOnlyList<IncludeDiagnostic> directives)
            {
                Files = files;
                Directives = directives;
            }

            /// <summary>O que os includes trazem, sem repetir arquivo (era o Resolve).</summary>
            public IReadOnlyList<IncludedFile> Files { get; }

            /// <summary>Uma entrada por diretiva do hospedeiro (era o Diagnose).</summary>
            public IReadOnlyList<IncludeDiagnostic> Directives { get; }

            // Para quem não tem arquivo em disco (buffer sem ITextDocument):
            // não paga alocação por hover.
            public static readonly AnalyzeResult Empty =
                new AnalyzeResult(Array.Empty<IncludedFile>(), Array.Empty<IncludeDiagnostic>());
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

        // Para quem só tem o texto: parseia o hospedeiro aqui (uma vez).
        public static AnalyzeResult Analyze(string text, string baseFilePath)
        {
            return Analyze(text, text == null ? null : AspParser.Parse(text), baseFilePath);
        }

        // Para quem JÁ parseou: os três consumidores de produção têm o
        // ParseResult do BufferParseCache na mão, e passá-lo é o que faz o
        // texto hospedeiro ser parseado ZERO vezes aqui dentro.
        public static AnalyzeResult Analyze(string text, ParseResult parse, string baseFilePath)
        {
            if (text == null || parse == null || baseFilePath == null) return AnalyzeResult.Empty;

            var arquivos = new List<IncludedFile>();
            var diretivas = new List<IncludeDiagnostic>();
            var baseDir = Path.GetDirectoryName(Path.GetFullPath(baseFilePath)) ?? "";
            var visitados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var diretiva in ExtrairDiretivas(text, parse))
            {
                // Uma pergunta, duas vistas: antes Resolve e Diagnose chamavam
                // Combinar cada um para a MESMA diretiva.
                var combinou = Combinar(baseDir, diretiva.Caminho, out var caminho, out var motivo);

                if (combinou)
                    Collect(caminho, visitados, arquivos, 0);

                diretivas.Add(Desfecho(diretiva, combinou, caminho, motivo));
            }

            return new AnalyzeResult(arquivos, diretivas);
        }

        // A diretiva cujo token cobre a posição. A regra do span mora aqui
        // porque o hover e a navegação precisam da MESMA resposta: o token vai
        // de "<!--#include" até o começo do "-->", então o fim do token não
        // responde — inclusive o texto no meio de file="...".
        public static IncludeDiagnostic DirectiveAt(
            IReadOnlyList<IncludeDiagnostic> diretivas, int position)
        {
            if (diretivas == null) return null;
            foreach (var d in diretivas)
                if (position >= d.Start && position < d.Start + d.Length) return d;
            return null;
        }

        // Diz se a posição cai no token de QUALQUER diretiva, inclusive
        // virtual= (que a resolução não cobre). A navegação usa isto para dar
        // precedência à diretiva: dentro dela, o caminho não é nome de função.
        public static bool IsDirectiveAt(IReadOnlyList<Token> tokens, int position)
        {
            if (tokens == null) return false;
            foreach (var token in tokens)
                if (token.Kind == TokenKind.IncludeDirective
                    && position >= token.Start && position < token.Start + token.Length)
                    return true;
            return false;
        }

        // Para quem tem o texto e o parse: só toca em disco quando a posição
        // está dentro de uma diretiva. Clique em código comum não paga a
        // análise dos includes.
        public static IncludeDiagnostic DirectiveAt(
            string text, ParseResult parse, string baseFilePath, int position)
        {
            if (!IsDirectiveAt(parse?.Tokens, position)) return null;
            return DirectiveAt(Analyze(text, parse, baseFilePath).Directives, position);
        }

        // O desfecho de UMA diretiva. Recebe a resposta do Combinar em vez de
        // perguntar de novo: quem pergunta é o Analyze.
        private static IncludeDiagnostic Desfecho(
            Diretiva diretiva, bool combinou, string caminho, Motivo motivo)
        {
            if (!combinou)
                return new IncludeDiagnostic(diretiva.Caminho, null,
                    motivo == Motivo.Enraizado ? IncludeStatus.Rooted : IncludeStatus.InvalidPath,
                    0, diretiva.Start, diretiva.Length);

            if (Ler(caminho, out var leitura) == null)
                return new IncludeDiagnostic(diretiva.Caminho, caminho, StatusDe(leitura),
                    0, diretiva.Start, diretiva.Length);

            // Coleta com visitados próprios: a contagem é o que ESTA diretiva
            // traz (o alvo e os incluídos dele), não o acumulado das outras.
            // O Ler é cacheado, então isto não volta ao disco.
            var propria = new List<IncludedFile>();
            Collect(caminho, new HashSet<string>(StringComparer.OrdinalIgnoreCase), propria, 0);
            return new IncludeDiagnostic(diretiva.Caminho, caminho, IncludeStatus.Resolved,
                propria.Sum(f => f.Declarations.Count), diretiva.Start, diretiva.Length);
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
                if (Combinar(dir, include, out var caminho, out _))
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

        // Motivo de a diretiva não entrar na resolução de caminho. São três
        // estados, e o resto do arquivo só precisa saber QUAL foi (o status
        // público sai daqui, não de uma segunda pergunta).
        private enum Motivo { Ok, Enraizado, Invalido }

        // No IIS, file= é relativo ao documento que inclui (absoluto é
        // virtual=): caminho enraizado não é resolvido — antes, um
        // file="C:\..." lia qualquer arquivo da máquina.
        //
        // A pergunta "é enraizado?" mora AQUI DENTRO, e não fora: no .NET
        // Framework IsPathRooted lança ArgumentException com caractere inválido
        // no caminho (medido: `file="a|b.asp"` → "Illegal characters in path."),
        // e o Vsix roda em net48 — perguntar fora do try deixava o hover mudo,
        // que é o defeito que o Diagnose existe para remover.
        private static bool Combinar(string dir, string include, out string caminho, out Motivo motivo)
        {
            caminho = null;
            motivo = Motivo.Invalido;
            if (string.IsNullOrWhiteSpace(include)) return false;
            try
            {
                if (Path.IsPathRooted(include)) { motivo = Motivo.Enraizado; return false; }
                caminho = Path.GetFullPath(Path.Combine(dir, include));
            }
            catch (ArgumentException) { return false; }        // caractere inválido no caminho
            catch (NotSupportedException) { return false; }    // formato de caminho não suportado
            catch (PathTooLongException) { return false; }
            motivo = Motivo.Ok;
            return true;
        }
    }
}
