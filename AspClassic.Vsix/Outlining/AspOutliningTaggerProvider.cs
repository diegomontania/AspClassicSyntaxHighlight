using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Outlining
{
    // Content type do .asp no VS 2026 é "WebForms" (bases: code) — verificado
    // no Marco 0 via IFileExtensionRegistryService. A view é de projeção
    // (WebFormsProjection), mas o tagger roda no buffer de disco, content
    // type "WebForms".
    [Export(typeof(ITaggerProvider))]
    [ContentType("WebForms")]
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
