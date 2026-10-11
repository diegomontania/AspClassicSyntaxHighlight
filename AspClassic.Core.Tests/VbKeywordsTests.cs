using System;
using System.Collections.Generic;
using System.Linq;
using AspClassic.Core.Coloring;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;
using Xunit;

namespace AspClassic.Core.Tests
{
    /// <summary>
    /// VbKeywords é a fonte única do vocabulário com cor: o lexer pergunta o que
    /// é TokenKind.Keyword, o classifier pergunta o papel (e traduz papel ->
    /// cor). Estes testes pinam as DUAS pontas, porque "keyword sem papel" e
    /// "papel que não colore" são o mesmo defeito visto de lados diferentes.
    /// </summary>
    public class VbKeywordsTests
    {
        // Toda palavra que o lexer emite como Keyword tem papel declarado. Sem
        // isso ela cairia no fallback azul do classifier e a categoria seria
        // acidente, não decisão.
        [Fact]
        public void TodoTokenKeyword_TemPapel()
        {
            var semPapel = VbKeywords.TokenKeywords
                .Where(w => VbKeywords.RoleOf(w) == null)
                .OrderBy(w => w, StringComparer.Ordinal)
                .ToList();

            Assert.Empty(semPapel);
        }

        // A ponta da cor: a categoria que o classifier dá à palavra isolada é a
        // do papel dela. Percorre a TABELA inteira (não uma lista fixa no
        // teste), então palavra nova entra na verificação sozinha.
        [Fact]
        public void PapelDaPalavra_EhACorQueOClassifierDa()
        {
            Assert.NotEmpty(VbKeywords.Vocabulary);

            foreach (var palavra in VbKeywords.Vocabulary)
            {
                var src = "<% " + palavra + " %>";
                var inicio = src.IndexOf(palavra, StringComparison.Ordinal);
                    var categoria = AspTokenClassifier.Classify(AspParser.Parse(src), src)
                        .First(t => t.Start == inicio).Category;

                Assert.Equal(CorDe(VbKeywords.RoleOf(palavra)), categoria);
            }
        }

        // Os três papéis não se sobrepõem: a tabela é uma função (uma palavra,
        // um papel). Sem isto, mover uma palavra de lista mudaria a cor sem
        // ninguém notar.
        [Fact]
        public void Vocabulario_NaoRepetePalavra()
        {
            var palavras = VbKeywords.Vocabulary.ToList();
            Assert.Equal(palavras.Count, palavras.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [Fact]
        public void AbreDefinicao_SoAsQuatroPalavrasDeDefinicao()
        {
            Assert.True(VbKeywords.OpensDefinition("Function"));
            Assert.True(VbKeywords.OpensDefinition("sub"));
            Assert.True(VbKeywords.OpensDefinition("Class"));
            Assert.True(VbKeywords.OpensDefinition("Property"));
            Assert.False(VbKeywords.OpensDefinition("Dim"));
            Assert.False(VbKeywords.OpensDefinition("Set"));
            Assert.False(VbKeywords.OpensDefinition(null));
        }

        // None para palavra SEM papel: o classifier nunca devolve None para um
        // identificador (vira Variable), então o assert acusa o nome da palavra
        // em vez de passar em silêncio.
        private static AspTokenCategory CorDe(VbKeywordRole? papel)
        {
            switch (papel)
            {
                case VbKeywordRole.ControlFlow: return AspTokenCategory.ControlFlow;
                case VbKeywordRole.Modifier: return AspTokenCategory.Modifier;
                case VbKeywordRole.Declaration: return AspTokenCategory.VbKeyword;
                default: return AspTokenCategory.None;
            }
        }
    }
}
