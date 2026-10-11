using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.PairHighlight
{
    // Content type "WebForms": mesmo buffer do outlining (Marco 0).
    //
    // Provider de VIEW (IViewTaggerProvider), não de buffer: o estado do par
    // vive na propriedade da view e há um tagger por view, então o par de uma
    // view não aparece na outra quando o mesmo .asp está no split.
    [Export(typeof(IViewTaggerProvider))]
    [ContentType("WebForms")]
    [TagType(typeof(TextMarkerTag))]
    internal sealed class AspPairTaggerProvider : IViewTaggerProvider
    {
        public ITagger<T> CreateTagger<T>(ITextView textView, ITextBuffer buffer) where T : ITag
        {
            return textView.Properties.GetOrCreateSingletonProperty(
                () => new AspPairTagger(buffer, textView)) as ITagger<T>;
        }
    }
}
