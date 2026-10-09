using System.ComponentModel.Composition;
using System.Windows.Media;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Coloring
{
    // Marco 1: o WebForms colore VBScript pelo colorizer legado, cujos tipos
    // de classificação são "VBScript Keyword" etc. (bridged no format map
    // moderno — o tema define as cores). Sobrescrever = exportar um formato
    // com NOME ÚNICO apontando para o TYPE legado via [ClassificationType],
    // com ordem acima do tema. (Nome duplicado = ImportCardinalityMismatch —
    // o nome precisa ser nosso; o type é que amarra.)
    // Cores do tema escuro do VS Code.

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = "VBScript Keyword")]
    [Name("AspClassic VBScript Keyword")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VbScriptKeywordFormat : ClassificationFormatDefinition
    {
        public VbScriptKeywordFormat()
        {
            DisplayName = "ASP Classic — VBScript Keyword";
            ForegroundColor = Color.FromRgb(0x56, 0x9C, 0xD6); // azul
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = "VBScript Function")]
    [Name("AspClassic VBScript Function")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VbScriptFunctionFormat : ClassificationFormatDefinition
    {
        public VbScriptFunctionFormat()
        {
            DisplayName = "ASP Classic — VBScript Function";
            ForegroundColor = Color.FromRgb(0xDC, 0xDC, 0xAA); // amarelo claro
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = "VBScript Function Block")]
    [Name("AspClassic VBScript Function Block")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VbScriptFunctionBlockFormat : ClassificationFormatDefinition
    {
        public VbScriptFunctionBlockFormat()
        {
            DisplayName = "ASP Classic — VBScript Function Block";
            ForegroundColor = Color.FromRgb(0xDC, 0xDC, 0xAA);
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = "VBScript Function Block Start")]
    [Name("AspClassic VBScript Function Block Start")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VbScriptFunctionBlockStartFormat : ClassificationFormatDefinition
    {
        public VbScriptFunctionBlockStartFormat()
        {
            DisplayName = "ASP Classic — VBScript Function Block Start";
            ForegroundColor = Color.FromRgb(0xDC, 0xDC, 0xAA);
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = "VBScript String")]
    [Name("AspClassic VBScript String")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VbScriptStringFormat : ClassificationFormatDefinition
    {
        public VbScriptStringFormat()
        {
            DisplayName = "ASP Classic — VBScript String";
            ForegroundColor = Color.FromRgb(0xCE, 0x91, 0x78); // laranja
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = "VBScript Comment")]
    [Name("AspClassic VBScript Comment")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VbScriptCommentFormat : ClassificationFormatDefinition
    {
        public VbScriptCommentFormat()
        {
            DisplayName = "ASP Classic — VBScript Comment";
            ForegroundColor = Color.FromRgb(0x6A, 0x99, 0x55); // verde
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = "VBScript Number")]
    [Name("AspClassic VBScript Number")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VbScriptNumberFormat : ClassificationFormatDefinition
    {
        public VbScriptNumberFormat()
        {
            DisplayName = "ASP Classic — VBScript Number";
            ForegroundColor = Color.FromRgb(0xB5, 0xCE, 0xA8); // verde claro
        }
    }
}
