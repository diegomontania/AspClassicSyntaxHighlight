using System.Reflection;
using AspClassic.Core.Model;
using AspClassic.Vsix.IntelliSense;
using AspClassic.Vsix.Support;
using AspClassic.Vsix.Outlining;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// AspCompletionSource — o parse compartilhado por buffer.
    ///
    /// O completion era o único consumidor do Vsix com parse próprio
    /// (_cachedSnapshot/_cachedParse + AspParser.Parse direto em
    /// AugmentCompletionSession): cada edição parseava o mesmo texto 2×, contra
    /// o contrato declarado em AspClassic.Vsix/Support/BufferParseCache.cs:8-12
    /// ("um parse por edit, não um por consumidor").
    ///
    /// O corpo de AugmentCompletionSession não é alcançável fora do IDE (exige
    /// ICompletionSession e, atrás dele, IWpfTextView/IBufferGraph, que não têm
    /// duplo em TestDoubles.cs). O que se pina aqui é a fiação do cache, lida
    /// por reflexão — mesma técnica já usada em AspQuickInfoDefinitionLineTests.
    /// </summary>
    public class AspCompletionSourceTests
    {
        private static readonly FieldInfo CacheField = typeof(AspCompletionSource)
            .GetField("_cache", BindingFlags.NonPublic | BindingFlags.Instance);

        // Antes do V4 este campo não existia (o completion guardava
        // _cachedSnapshot/_cachedParse): CacheField é null e o teste falha.
        [Fact]
        public void Construtor_LigaOCompletionAoCacheDoBuffer()
        {
            var buffer = new TextBufferForTests("Response.Wr");

            var source = new AspCompletionSource(buffer);

            Assert.NotNull(CacheField);
            var cache = CacheField.GetValue(source) as BufferParseCache;
            Assert.NotNull(cache);
            Assert.Same(buffer, cache.Buffer);
        }

        // O ponto do V4: a instância usada pelo completion tem de ser a MESMA
        // que os outros consumidores do buffer recebem, senão cada um volta a
        // parsear por conta própria.
        [Fact]
        public void CacheDoCompletion_EOMesmoDosOutrosConsumidores()
        {
            var buffer = new TextBufferForTests("<% If a Then %>\r\nx = 1\r\n<% End If %>");
            var source = new AspCompletionSource(buffer);

            var esperado = BufferParseCache.Get(buffer, AspParser.Parse);
            _ = new AspOutliningTagger(buffer);

            Assert.Same(esperado, CacheField.GetValue(source));
        }
    }
}
