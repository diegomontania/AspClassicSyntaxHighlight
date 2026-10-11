using System;
using System.Collections.Generic;

namespace AspClassic.Core.Lexing
{
    /// <summary>
    /// Vocabulário de palavras-chave VBScript — UMA fonte de verdade.
    /// O lexer tokeniza <see cref="TokenKind.Keyword"/> a partir de
    /// <see cref="TokenKeywords"/>; o classifier colore a partir de
    /// <see cref="Resume"/> e das suas próprias categorias de cor; o
    /// StructureBuilder pergunta fatos nomeados daqui em vez de re-derivar
    /// do texto cru do token.
    /// </summary>
    public static class VbKeywords
    {
        /// <summary>
        /// Palavras que o lexer emite como <see cref="TokenKind.Keyword"/>.
        /// São as palavras de bloco/diretiva que a estrutura precisa ver;
        /// o restante do vocabulário VBScript chega como Identifier e é
        /// colorido pelo classifier.
        /// </summary>
        public static readonly HashSet<string> TokenKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "if", "then", "else", "elseif", "end", "sub", "function", "class", "property",
            "get", "let", "set", "for", "each", "next", "do", "loop", "while", "until",
            "wend", "select", "case", "with", "exit", "enum", "public", "private"
            // Sem "rem": o lexer roteia REM isolado para TokenKind.Comment antes
            // de consultar este conjunto (AspLexer, ramo do REM), então a entrada
            // era inalcançável — o comentário já sai como Comment de qualquer
            // jeito. O teste RemIsolado_IniciaComentario pina o comportamento.
        };

        /// <summary>
        /// "resume" — palavra de "On Error Resume Next"/"On Error Goto 0".
        /// Deliberadamente FORA de <see cref="TokenKeywords"/>: não é palavra
        /// de bloco, então o lexer a entrega como Identifier. Fica aqui como
        /// fato único para que o classifier (cor) e o guard do StructureBuilder
        /// nunca discordem sobre o papel dela.
        /// </summary>
        public const string Resume = "resume";

        /// <summary>
        /// O token anterior inicia "On Error Resume Next"? O "Next" da frase
        /// não fecha um For. O guard pergunta isto em vez de comparar texto
        /// cru, para que a regra tenha um dono.
        /// </summary>
        public static bool IsResume(string word)
            => string.Equals(word, Resume, StringComparison.OrdinalIgnoreCase);
    }
}
