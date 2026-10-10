using System;

namespace AspClassic.Core.Lexing
{
    /// <summary>Range de identificador num texto. Puro, sem dependência de editor.</summary>
    public readonly struct WordSpan
    {
        public WordSpan(int start, int length, string owner)
        {
            Start = start;
            Length = length;
            Owner = owner;
        }

        public int Start { get; }
        public int Length { get; }
        public int End => Start + Length;

        // Nome do objeto dono quando a palavra segue um "." (ex.: "Request"
        // em "Request.QueryString"); null caso contrário. O ponto é invariante
        // do texto, então a leitura é adjacente:
        public string Owner { get; }
    }

    public static class WordSpans
    {
        private static bool IsPart(char c) => char.IsLetterOrDigit(c) || c == '_';

        /// <summary>Identificador que contém (ou termina em) <paramref name="pos"/>.</summary>
        public static WordSpan At(string text, int pos)
        {
            if (string.IsNullOrEmpty(text)) return new WordSpan(0, 0, null);
            if (pos < 0) pos = 0;
            if (pos > text.Length) pos = text.Length;

            int start = pos;
            while (start > 0 && IsPart(text[start - 1])) start--;
            int end = pos;
            while (end < text.Length && IsPart(text[end])) end++;

            return new WordSpan(start, end - start, OwnerBefore(text, start));
        }

        /// <summary>Prefixo parcial imediatamente antes de <paramref name="pos"/> (para completion).</summary>
        public static WordSpan PrefixBefore(string text, int pos)
        {
            if (string.IsNullOrEmpty(text)) return new WordSpan(0, 0, null);
            if (pos < 0) pos = 0;
            if (pos > text.Length) pos = text.Length;

            int start = pos;
            while (start > 0 && IsPart(text[start - 1])) start--;
            return new WordSpan(start, pos - start, OwnerBefore(text, start));
        }

        // Mesma regra do IsDotAdjacent do lexer ("palavra precedida de ponto"),
        // derivada aqui do TEXTO porque o WordSpan não carrega token. O
        // wordStart >= 2 (e não >= 1) é deliberado: em ".Write" o dono seria a
        // string vazia, e um dono vazio faria o consumidor procurar membro de
        // "" em vez de cair no lookup global. Sem identificador antes do ponto
        // não há dono.
        private static string OwnerBefore(string text, int wordStart)
        {
            if (wordStart >= 2 && text[wordStart - 1] == '.')
            {
                int j = wordStart - 2;
                while (j > 0 && IsPart(text[j - 1])) j--;
                return text.Substring(j, wordStart - 1 - j);
            }
            return null;
        }
    }
}
