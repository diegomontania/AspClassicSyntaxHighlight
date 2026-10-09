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

                // Membro após "." do objeto dono: o lexer não emite token para
                // o ponto — os dois identifiers ficam separados por 1 char.
                // O caractere entre eles PRECISA ser "." (um espaço também
                // deixa gap de 1). A tabela por objeto CORRIGE o context-free.
                if (t.Kind == TokenKind.Identifier && i > 0
                    && tokens[i - 1].Kind == TokenKind.Identifier
                    && tokens[i - 1].End + 1 == t.Start
                    && text != null && tokens[i - 1].End < text.Length
                    && text[tokens[i - 1].End] == '.')
                {
                    var objName = tokens[i - 1].Text;
                    if (AspObjectMembers.IsKnownObject(objName))
                    {
                        if (AspObjectMembers.TryGet(objName, t.Text, out var memberCategory))
                            category = memberCategory;
                        else
                            category = AspTokenCategory.None; // não pertence a este objeto
                    }
                }

                // Identificador comum que sobrou: variável (cinza). Só existe
                // em modo ASP — o lexer não tokeniza texto HTML.
                if (t.Kind == TokenKind.Identifier && category == AspTokenCategory.None)
                {
                    category = AspTokenCategory.Variable;
                }

                result.Add(new ClassifiedToken(t.Start, t.Length, category));
            }
            return result;
        }
    }
}
