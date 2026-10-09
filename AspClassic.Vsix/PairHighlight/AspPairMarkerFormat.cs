using System.ComponentModel.Composition;
using System.Windows.Media;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.PairHighlight
{
    [Export(typeof(EditorFormatDefinition))]
    [Name(AspPairMarkerFormat.FormatName)]
    [UserVisible(true)]
    internal sealed class AspPairMarkerFormat : MarkerFormatDefinition
    {
        public const string FormatName = "AspClassic.PairHighlight";

        public AspPairMarkerFormat()
        {
            DisplayName = "ASP Classic Pair Highlight";
            // Azul acinzentado claro: visível nos temas claro e escuro sem brigar
            // com a seleção.
            BackgroundBrush = new SolidColorBrush(Color.FromRgb(0x9A, 0xC8, 0xE8));
            ZOrder = 5;
        }
    }
}
