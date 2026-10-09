using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.PairHighlight
{
    // Content type "WebForms": mesmo buffer do outlining (Marco 0).
    [Export(typeof(ITaggerProvider))]
    [ContentType("WebForms")]
    [TagType(typeof(TextMarkerTag))]
    internal sealed class AspPairTaggerProvider : ITaggerProvider
    {
        public ITagger<T> CreateTagger<T>(ITextBuffer buffer) where T : ITag
        {
            return buffer.Properties.GetOrCreateSingletonProperty(
                () => new AspPairTagger(buffer)) as ITagger<T>;
        }
    }
}
