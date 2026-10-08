using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Outlining
{
    // Content type "htmlx" é a aposta inicial (editor HTML do VS abre .asp).
    // O ContentTypeLogger em Diagnostics confirma o tipo real no VS 2026.
    [Export(typeof(ITaggerProvider))]
    [ContentType("htmlx")]
    [TagType(typeof(IOutliningRegionTag))]
    internal sealed class AspOutliningTaggerProvider : ITaggerProvider
    {
        public ITagger<T> CreateTagger<T>(ITextBuffer buffer) where T : ITag
        {
            return buffer.Properties.GetOrCreateSingletonProperty(
                () => new AspOutliningTagger(buffer)) as ITagger<T>;
        }
    }
}
