using System.Collections.Generic;
using System.Linq;
using AspClassic.Core.Coloring;
using AspClassic.Core.Model;
using AspClassic.Vsix.Coloring;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Classification;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// AspProjectionClassifier: o modulo que traduz o resultado do Core
    /// (Classify) para spans do editor, resolvendo o nome do tipo no registry
    /// de classificacao. A parte rica (categoria de cada token) e coberta no
    /// Core; o que so existe aqui e o lookup no registry e o filtro de span.
    /// </summary>
    public class AspProjectionClassifierTests
    {
        private const string Text = "<% If x = 1 Then ' fim %>";

        private static IReadOnlyList<ClassifiedToken> TokensDoCore()
        {
            return AspTokenClassifier.Classify(AspParser.Parse(Text), Text);
        }

        private static SnapshotSpan Tudo(ITextBuffer buffer)
        {
            return new SnapshotSpan(buffer.CurrentSnapshot, 0, buffer.CurrentSnapshot.Length);
        }

        private static AspProjectionClassifier Classifier(ITextBuffer buffer,
            IClassificationTypeRegistryService registry)
        {
            return new AspProjectionClassifier(buffer, registry);
        }

        [Fact]
        public void ContextoSemRegistry_NaoClassifica()
        {
            var buffer = new TextBufferForTests(Text);

            var spans = Classifier(buffer, null).GetClassificationSpans(Tudo(buffer));

            Assert.Empty(spans);
        }

        [Fact]
        public void TipoNaoRegistrado_E_Omitido()
        {
            var buffer = new TextBufferForTests(Text);
            var registry = new ClassificationTypeRegistryForTests();

            var spans = Classifier(buffer, registry).GetClassificationSpans(Tudo(buffer));

            Assert.Empty(spans);
        }

        [Fact]
        public void TipoRegistrado_ViraSpan_ComONomePedidoAoRegistry()
        {
            var buffer = new TextBufferForTests(Text);
            var registry = new ClassificationTypeRegistryForTests(AspTokenCategoryNames.Delimiter);

            var spans = Classifier(buffer, registry).GetClassificationSpans(Tudo(buffer));

            int esperados = TokensDoCore().Count(t => t.Category == AspTokenCategory.AspDelimiter);
            Assert.True(esperados > 0, "o texto do teste precisa conter delimitador ASP");
            Assert.Equal(esperados, spans.Count);
            Assert.All(spans, s => Assert.Equal(AspTokenCategoryNames.Delimiter,
                s.ClassificationType.Classification));
        }

        [Fact]
        public void RegistryCompleto_CobreTodoTokenComNome()
        {
            var buffer = new TextBufferForTests(Text);
            var nomes = TokensDoCore()
                .Select(t => AspTokenCategoryNames.TypeNameFor(t.Category))
                .Where(n => n != null)
                .Distinct()
                .ToArray();
            var registry = new ClassificationTypeRegistryForTests(nomes);

            var spans = Classifier(buffer, registry).GetClassificationSpans(Tudo(buffer));

            int esperados = TokensDoCore()
                .Count(t => AspTokenCategoryNames.TypeNameFor(t.Category) != null);
            Assert.Equal(esperados, spans.Count);
        }

        [Fact]
        public void SpansCarregamAsPosicoesDoCore()
        {
            var buffer = new TextBufferForTests(Text);
            var registry = new ClassificationTypeRegistryForTests(
                TokensDoCore()
                    .Select(t => AspTokenCategoryNames.TypeNameFor(t.Category))
                    .Where(n => n != null)
                    .Distinct()
                    .ToArray());

            var spans = Classifier(buffer, registry).GetClassificationSpans(Tudo(buffer));

            var esperados = TokensDoCore()
                .Where(t => AspTokenCategoryNames.TypeNameFor(t.Category) != null)
                .Select(t => new { t.Start, t.Length })
                .ToArray();
            var obtidos = spans.Select(s => new { Start = s.Span.Start.Position, Length = s.Span.Length })
                .ToArray();
            Assert.Equal(esperados, obtidos);
        }

        [Fact]
        public void SpanConsultadoFiltraOsTokens()
        {
            var buffer = new TextBufferForTests(Text);
            var registry = new ClassificationTypeRegistryForTests(
                TokensDoCore()
                    .Select(t => AspTokenCategoryNames.TypeNameFor(t.Category))
                    .Where(n => n != null)
                    .Distinct()
                    .ToArray());
            var classifier = Classifier(buffer, registry);

            var tudo = classifier.GetClassificationSpans(Tudo(buffer));
            var recorte = classifier.GetClassificationSpans(new SnapshotSpan(buffer.CurrentSnapshot, 0, 3));

            Assert.True(tudo.Count > recorte.Count, "o recorte precisa excluir algum token");
            Assert.All(recorte, s => Assert.True(s.Span.Start.Position < 3));
        }

        [Fact]
        public void BufferMudou_DisparaClassificationChanged()
        {
            var buffer = new TextBufferForTests(Text);
            var classifier = Classifier(buffer, null);
            int disparos = 0;
            classifier.ClassificationChanged += (s, e) => disparos++;

            buffer.RaiseChanged();

            Assert.Equal(1, disparos);
        }

        [Fact]
        public void CacheDeParse_E_CompartilhadoComOsOutrosConsumidores()
        {
            var buffer = new TextBufferForTests(Text);

            Classifier(buffer, null);

            Assert.IsType<AspClassic.Vsix.Support.BufferParseCache>(
                buffer.Properties.GetProperty(typeof(AspClassic.Vsix.Support.BufferParseCache)));
        }
    }
}
