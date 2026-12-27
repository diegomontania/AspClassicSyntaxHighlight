using System;
using System.Collections.Generic;
using System.Linq;
using AspClassic.Vsix.Outlining;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Tagging;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// AspOutliningTagger — o contrato R8 ("scanner que lança não quebra o
    /// editor") tem de valer para a ENUMERAÇÃO, não só para a criação do
    /// enumerável. O GetTags original era um iterador: o try envolvia apenas
    /// o `return GetTagsCore(spans)`, que devolve um estado preguiçoso sem
    /// executar nada; a exceção só aparecia quando o agregador do editor
    /// enumerava — fora de qualquer try — e derrubava a atualização do
    /// outlining da view inteira.
    /// </summary>
    public class AspOutliningTaggerTests
    {
        private const string Fonte = "<% If a Then %>\r\nx = 1\r\n<% End If %>";

        private static NormalizedSnapshotSpanCollection Tudo(ITextSnapshot snapshot) =>
            new NormalizedSnapshotSpanCollection(new SnapshotSpan(snapshot, 0, snapshot.Length));

        [Fact]
        public void FalhaNaLeituraDoTexto_DevolveColecaoVaziaSemLancar()
        {
            var buffer = new TextBufferForTests("x", lancarAoLerTexto: true);
            var tagger = new AspOutliningTagger(buffer);

            // O bug: GetTags nao lancava (a excecao ficava guardada no
            // iterator) e explodia aqui, no ToList do enumerador.
            var tags = tagger.GetTags(Tudo(buffer.CurrentSnapshot));

            Assert.Empty(tags.ToList());
        }

        [Fact]
        public void TextoComBloco_DevolveAsRegioes()
        {
            var buffer = new TextBufferForTests(Fonte);
            var tagger = new AspOutliningTagger(buffer);

            var tags = tagger.GetTags(Tudo(buffer.CurrentSnapshot)).ToList();

            Assert.NotEmpty(tags);
            foreach (var tag in tags)
            {
                Assert.True(tag.Span.Start >= 0 && tag.Span.End <= Fonte.Length);
                Assert.False(tag.Tag.IsDefaultCollapsed);
                // só o "...": a primeira linha continua no editor, no lugar dela
                Assert.Equal("...", tag.Tag.CollapsedForm);
                Assert.Equal("<% If a Then %>".Length, tag.Span.Start.Position);
                Assert.Equal(Fonte, ((SnapshotSpan)tag.Tag.CollapsedHintForm).GetText());
            }
        }

        // Contrato deliberado (AspOutliningTagger.cs:40-43): SEM guard de spans
        // vazio. O outlining manager do VS 2026 re-consulta com colecao vazia
        // em eventos de view (focus/projecao) e limpa TODAS as regioes se o
        // tagger nao devolver nada — entao a colecao vazia tem de devolver as
        // regioes COMPLETAS, e nao uma lista vazia. Pinado para que "otimizar"
        // com um guard nao reintroduza o colapso sumindo ao trocar de janela.
        [Fact]
        public void ColecaoDeSpansVazia_AindaDevolveTodasAsRegioes()
        {
            var buffer = new TextBufferForTests(Fonte);
            var tagger = new AspOutliningTagger(buffer);

            var comSpans = tagger.GetTags(Tudo(buffer.CurrentSnapshot)).ToList();
            var semSpans = tagger.GetTags(new NormalizedSnapshotSpanCollection()).ToList();

            Assert.NotEmpty(comSpans);
            Assert.Equal(comSpans.Count, semSpans.Count);
        }

        // O Edit.CollapseToDefinitions do editor colapsa as regiões cujo tag
        // tem IsImplementation == true. Métodos precisam estar marcados;
        // blocos de controle não (o comando nativo os expande antes).
        [Fact]
        public void Tags_SoMetodosSaoImplementacao()
        {
            const string src = "<% Sub S() %>\r\n<% If a Then %>\r\nx\r\n<% End If %>\r\n<% End Sub %>";
            var buffer = new TextBufferForTests(src);
            var tagger = new AspOutliningTagger(buffer);

            var tags = tagger.GetTags(Tudo(buffer.CurrentSnapshot)).ToList();

            var sub = tags.Single(t => t.Span.Start == "<% Sub S() %>".Length);
            Assert.True(sub.Tag.IsImplementation);
            var ifTag = tags.Single(t => t.Span.Start > "<% Sub S() %>".Length);
            Assert.False(ifTag.Tag.IsImplementation);
        }
    }
}
