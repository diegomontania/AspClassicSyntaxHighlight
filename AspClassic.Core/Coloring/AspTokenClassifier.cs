using System;
using System.Collections.Generic;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;

namespace AspClassic.Core.Coloring
{
    // Classificação rica por token (mapa do documento asp-classic-support,
    // seções 4/5/7, com as correções da seção 9): contexto-aware — nome de
    // função, parâmetros, membros intrínsecos só após ".", objetos quando
    // seguidos de ".". Puro e testável; o VSIX renderiza.
    public sealed class ClassifiedToken
    {
        public ClassifiedToken(int start, int length, AspTokenCategory category)
        {
            Start = start;
            Length = length;
            Category = category;
        }

        public int Start { get; }
        public int Length { get; }
        public AspTokenCategory Category { get; }
    }

    public static class AspTokenClassifier
    {
        public static IReadOnlyList<ClassifiedToken> Classify(ParseResult parse, string text)
        {
            var result = new List<ClassifiedToken>();
            if (parse == null) return result;
            var tokens = parse.Tokens;

            for (int i = 0; i < tokens.Count; i++)
            {
                var t = tokens[i];
                var category = AspTokenCategorizer.Map(t);

                // Nome de função/sub na definição (contexto: keyword anterior).
                if (t.Kind == TokenKind.Identifier && i > 0
                    && tokens[i - 1].Kind == TokenKind.Keyword
                    && (tokens[i - 1].Text.Equals("function", StringComparison.OrdinalIgnoreCase)
                        || tokens[i - 1].Text.Equals("sub", StringComparison.OrdinalIgnoreCase)
                        || tokens[i - 1].Text.Equals("class", StringComparison.OrdinalIgnoreCase)
                        || tokens[i - 1].Text.Equals("property", StringComparison.OrdinalIgnoreCase)))
                {
                    category = AspTokenCategory.FunctionName;
                }

                // Chamada de função criada pelo desenvolvedor: identificador
                // SEM categoria própria seguido de "(" adjacente
                // (entity.name.function do .vbs). Intrínsecos mantêm a sua cor.
                if (t.Kind == TokenKind.Identifier
                    && category == AspTokenCategory.None
                    && text != null && t.End < text.Length && text[t.End] == '(')
                {
                    category = AspTokenCategory.FunctionName;
                }

                // Identificador antes de ".": objeto intrínseco ou variável objeto.
                if (t.Kind == TokenKind.Identifier && i + 1 < tokens.Count
                    && tokens[i + 1].Kind == TokenKind.Unknown
                    && tokens[i + 1].Start == t.End) // ponto adjacente (sem espaço)
                {
                    // o próprio "." é Unknown; objeto só se for intrínseco
                    if (category != AspTokenCategory.AspObject)
                        category = AspTokenCategory.AspObject; // TODO: diferenciar variável objeto
                }

                // Membro após ".": intrinsic member se o objeto era intrínseco.
                if (t.Kind == TokenKind.Identifier && i > 0
                    && tokens[i - 1].Kind == TokenKind.Unknown
                    && tokens[i - 1].End == t.Start) // "." adjacente antes
                {
                    var before = i - 2;
                    var objName = before >= 0 && tokens[before].Kind == TokenKind.Identifier
                        ? tokens[before].Text : null;
                    if (objName != null && AspTokenCategorizer.IsAspObject(objName))
                        category = AspTokenCategory.IntrinsicMember;
                    else
                        category = AspTokenCategory.None; // membro de variável: sem cor própria
                }

                result.Add(new ClassifiedToken(t.Start, t.Length, category));
            }
            return result;
        }
    }
}
