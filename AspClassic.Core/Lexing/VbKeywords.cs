using System;
using System.Collections.Generic;

namespace AspClassic.Core.Lexing
{
    /// <summary>
    /// O papel de uma palavra do vocabulário VBScript. O lexer decide o que é
    /// <see cref="TokenKind.Keyword"/> por <see cref="VbKeywords.TokenKeywords"/>;
    /// o classifier decide a COR por este papel. Os dois lados leem a mesma
    /// tabela, então palavra nova entra num lugar só.
    /// </summary>
    public enum VbKeywordRole
    {
        /// <summary>Ramifica ou fecha bloco (If/Then/For/Each/Next/...).</summary>
        ControlFlow,

        /// <summary>
        /// Declara algo (Dim/Sub/Set/...) ou é operador-palavra/tipo reservado
        /// (And/Not/As/Integer/...).
        /// </summary>
        Declaration,

        /// <summary>Qualifica uma declaração (Public/Private/ByVal/...).</summary>
        Modifier,
    }

    /// <summary>
    /// Vocabulário de palavras-chave VBScript — UMA fonte de verdade.
    /// O lexer tokeniza <see cref="TokenKind.Keyword"/> a partir de
    /// <see cref="TokenKeywords"/>; o classifier colore a partir de
    /// <see cref="RoleOf"/>; o StructureBuilder pergunta fatos nomeados daqui
    /// (<see cref="IsResume"/>, <see cref="OpensDefinition"/>) em vez de
    /// re-derivar do texto cru do token.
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

        // A tabela de papéis. Antes ela vivia TRIPLICADA: o classifier tinha as
        // próprias listas de literais de fluxo/declaração/modificador, e uma
        // palavra nova em TokenKeywords não virava cor sem editar os dois
        // arquivos. Agora a palavra entra aqui e os dois lados a veem.
        //
        // Só o PAPEL mora aqui; a COR é decisão do classifier (ControlFlow ->
        // keyword.control, Declaration -> keyword.declaration, Modifier ->
        // keyword.modifier).
        private static readonly Dictionary<string, VbKeywordRole> RoleByWord =
            new Dictionary<string, VbKeywordRole>(StringComparer.OrdinalIgnoreCase)
            {
                // --- Fluxo: as que o lexer emite como Keyword... ---
                { "if", VbKeywordRole.ControlFlow },
                { "then", VbKeywordRole.ControlFlow },
                { "else", VbKeywordRole.ControlFlow },
                { "elseif", VbKeywordRole.ControlFlow },
                { "end", VbKeywordRole.ControlFlow },
                { "for", VbKeywordRole.ControlFlow },
                { "each", VbKeywordRole.ControlFlow },
                { "next", VbKeywordRole.ControlFlow },
                { "do", VbKeywordRole.ControlFlow },
                { "loop", VbKeywordRole.ControlFlow },
                { "while", VbKeywordRole.ControlFlow },
                { "until", VbKeywordRole.ControlFlow },
                { "wend", VbKeywordRole.ControlFlow },
                { "select", VbKeywordRole.ControlFlow },
                { "case", VbKeywordRole.ControlFlow },
                { "with", VbKeywordRole.ControlFlow },
                { "exit", VbKeywordRole.ControlFlow },
                // ...e as que o lexer entrega como Identifier (não abrem bloco
                // por si, mas pertencem à frase: For i TO n STEP 1, For x IN y).
                { "to", VbKeywordRole.ControlFlow },
                { "step", VbKeywordRole.ControlFlow },
                { "in", VbKeywordRole.ControlFlow },

                // --- Declaração ---
                { "call", VbKeywordRole.Declaration },
                { "class", VbKeywordRole.Declaration },
                { "const", VbKeywordRole.Declaration },
                { "dim", VbKeywordRole.Declaration },
                { "redim", VbKeywordRole.Declaration },
                { "function", VbKeywordRole.Declaration },
                { "sub", VbKeywordRole.Declaration },
                { "property", VbKeywordRole.Declaration },
                { "set", VbKeywordRole.Declaration },
                { "let", VbKeywordRole.Declaration },
                { "get", VbKeywordRole.Declaration },
                { "new", VbKeywordRole.Declaration },
                { "randomize", VbKeywordRole.Declaration },
                { "option", VbKeywordRole.Declaration },
                { "explicit", VbKeywordRole.Declaration },
                { "on", VbKeywordRole.Declaration },
                { "error", VbKeywordRole.Declaration },
                { Resume, VbKeywordRole.Declaration },
                { "goto", VbKeywordRole.Declaration },
                { "preserve", VbKeywordRole.Declaration },
                { "stop", VbKeywordRole.Declaration },
                // palavras reservadas azuis (tipos e operadores-palavra)
                { "as", VbKeywordRole.Declaration },
                { "boolean", VbKeywordRole.Declaration },
                { "byte", VbKeywordRole.Declaration },
                { "currency", VbKeywordRole.Declaration },
                { "debug", VbKeywordRole.Declaration },
                { "double", VbKeywordRole.Declaration },
                { "enum", VbKeywordRole.Declaration },
                { "event", VbKeywordRole.Declaration },
                { "implements", VbKeywordRole.Declaration },
                { "integer", VbKeywordRole.Declaration },
                { "long", VbKeywordRole.Declaration },
                { "lset", VbKeywordRole.Declaration },
                { "raiseevent", VbKeywordRole.Declaration },
                { "rset", VbKeywordRole.Declaration },
                { "shared", VbKeywordRole.Declaration },
                { "single", VbKeywordRole.Declaration },
                { "type", VbKeywordRole.Declaration },
                { "variant", VbKeywordRole.Declaration },
                { "and", VbKeywordRole.Declaration },
                { "eqv", VbKeywordRole.Declaration },
                { "imp", VbKeywordRole.Declaration },
                { "is", VbKeywordRole.Declaration },
                { "like", VbKeywordRole.Declaration },
                { "mod", VbKeywordRole.Declaration },
                { "not", VbKeywordRole.Declaration },
                { "or", VbKeywordRole.Declaration },
                { "typeof", VbKeywordRole.Declaration },
                { "xor", VbKeywordRole.Declaration },

                // --- Modificador ---
                { "private", VbKeywordRole.Modifier },
                { "public", VbKeywordRole.Modifier },
                { "default", VbKeywordRole.Modifier },
                { "byref", VbKeywordRole.Modifier },
                { "byval", VbKeywordRole.Modifier },
            };

        // Palavras cujo identificador seguinte é o NOME da definição.
        private static readonly HashSet<string> DefinitionOpeners = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "function", "sub", "class", "property",
        };

        /// <summary>
        /// Papel da palavra, ou null quando ela não é vocabulário com cor
        /// própria (variável, membro, nome do usuário).
        /// </summary>
        public static VbKeywordRole? RoleOf(string word)
        {
            if (word == null) return null;
            return RoleByWord.TryGetValue(word, out var role) ? role : (VbKeywordRole?)null;
        }

        /// <summary>
        /// A tabela inteira, palavra por palavra. Existe para o teste poder
        /// percorrer o vocabulário sem repetir a lista (uma segunda lista no
        /// teste seria exatamente a duplicação que esta tabela elimina).
        /// </summary>
        public static IReadOnlyCollection<string> Vocabulary => RoleByWord.Keys;

        /// <summary>
        /// O token anterior inicia "On Error Resume Next"? O "Next" da frase
        /// não fecha um For. O guard pergunta isto em vez de comparar texto
        /// cru, para que a regra tenha um dono.
        /// </summary>
        public static bool IsResume(string word)
            => string.Equals(word, Resume, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// A palavra abre uma DEFINIÇÃO, isto é: o identificador seguinte é o
        /// nome dela ("Function Foo", "Sub Bar", "Class Baz"). O classifier
        /// pergunta isto em vez de comparar quatro literais soltos.
        /// </summary>
        public static bool OpensDefinition(string word)
            => word != null && DefinitionOpeners.Contains(word);
    }
}
