using System.ComponentModel.Composition;
using System.Windows.Media;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Coloring
{
    // Cores do tema Dark+ do VS Code (documento asp-classic-support §7).
    // Nomes de formato únicos; o [ClassificationType] amarra ao tipo rico.

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.KeywordControl)]
    [Name(AspClassificationTypes.KeywordControl + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class KeywordControlFormat : ClassificationFormatDefinition
    {
        public KeywordControlFormat()
        {
            DisplayName = "ASP Classic — Control Flow Keyword";
            ForegroundColor = Color.FromRgb(0xC5, 0x86, 0xC0); // rosa Dark+
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.KeywordDeclaration)]
    [Name(AspClassificationTypes.KeywordDeclaration + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class KeywordDeclarationFormat : ClassificationFormatDefinition
    {
        public KeywordDeclarationFormat()
        {
            DisplayName = "ASP Classic — Declaration Keyword";
            ForegroundColor = Color.FromRgb(0x56, 0x9C, 0xD6); // azul Dark+
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.KeywordModifier)]
    [Name(AspClassificationTypes.KeywordModifier + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class KeywordModifierFormat : ClassificationFormatDefinition
    {
        public KeywordModifierFormat()
        {
            DisplayName = "ASP Classic — Modifier";
            ForegroundColor = Color.FromRgb(0x56, 0x9C, 0xD6);
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.ConstantLanguage)]
    [Name(AspClassificationTypes.ConstantLanguage + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class ConstantLanguageFormat : ClassificationFormatDefinition
    {
        public ConstantLanguageFormat()
        {
            DisplayName = "ASP Classic — Language Constant";
            ForegroundColor = Color.FromRgb(0x56, 0x9C, 0xD6);
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.Operator)]
    [Name(AspClassificationTypes.Operator + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class OperatorFormat : ClassificationFormatDefinition
    {
        public OperatorFormat()
        {
            DisplayName = "ASP Classic — Operator";
            ForegroundColor = Color.FromRgb(0xD4, 0xD4, 0xD4); // cinza claro Dark+
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.VbString)]
    [Name(AspClassificationTypes.VbString + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VbStringFormat : ClassificationFormatDefinition
    {
        public VbStringFormat()
        {
            DisplayName = "ASP Classic — String";
            ForegroundColor = Color.FromRgb(0xCE, 0x91, 0x78);
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.VbComment)]
    [Name(AspClassificationTypes.VbComment + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VbCommentFormat : ClassificationFormatDefinition
    {
        public VbCommentFormat()
        {
            DisplayName = "ASP Classic — Comment";
            ForegroundColor = Color.FromRgb(0x6A, 0x99, 0x55);
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.VbNumber)]
    [Name(AspClassificationTypes.VbNumber + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VbNumberFormat : ClassificationFormatDefinition
    {
        public VbNumberFormat()
        {
            DisplayName = "ASP Classic — Number";
            ForegroundColor = Color.FromRgb(0xB5, 0xCE, 0xA8);
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.FunctionName)]
    [Name(AspClassificationTypes.FunctionName + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class FunctionNameFormat : ClassificationFormatDefinition
    {
        public FunctionNameFormat()
        {
            DisplayName = "ASP Classic — Function Name";
            ForegroundColor = Color.FromRgb(0xDC, 0xDC, 0xAA); // amarelo Dark+
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.IntrinsicObject)]
    [Name(AspClassificationTypes.IntrinsicObject + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class IntrinsicObjectFormat : ClassificationFormatDefinition
    {
        public IntrinsicObjectFormat()
        {
            DisplayName = "ASP Classic — Intrinsic Object";
            ForegroundColor = Color.FromRgb(0x4E, 0xC9, 0xB0); // ciano Dark+
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.IntrinsicCollection)]
    [Name(AspClassificationTypes.IntrinsicCollection + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class IntrinsicCollectionFormat : ClassificationFormatDefinition
    {
        public IntrinsicCollectionFormat()
        {
            DisplayName = "ASP Classic — Intrinsic Collection";
            ForegroundColor = Color.FromRgb(0x4E, 0xC9, 0xB0);
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.IntrinsicMember)]
    [Name(AspClassificationTypes.IntrinsicMember + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class IntrinsicMemberFormat : ClassificationFormatDefinition
    {
        public IntrinsicMemberFormat()
        {
            DisplayName = "ASP Classic — Intrinsic Member";
            ForegroundColor = Color.FromRgb(0xDC, 0xDC, 0xAA); // support.function Dark+
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.IntrinsicActionMember)]
    [Name(AspClassificationTypes.IntrinsicActionMember + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class IntrinsicActionMemberFormat : ClassificationFormatDefinition
    {
        public IntrinsicActionMemberFormat()
        {
            DisplayName = "ASP Classic — Intrinsic Action Member";
            ForegroundColor = Color.FromRgb(0x56, 0x9C, 0xD6); // azul (Write, Lock, Unlock)
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.BuiltinFunction)]
    [Name(AspClassificationTypes.BuiltinFunction + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class BuiltinFunctionFormat : ClassificationFormatDefinition
    {
        public BuiltinFunctionFormat()
        {
            DisplayName = "ASP Classic — Builtin Function";
            ForegroundColor = Color.FromRgb(0xDC, 0xDC, 0xAA);
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.BuiltinConstant)]
    [Name(AspClassificationTypes.BuiltinConstant + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class BuiltinConstantFormat : ClassificationFormatDefinition
    {
        public BuiltinConstantFormat()
        {
            DisplayName = "ASP Classic — Builtin Constant";
            ForegroundColor = Color.FromRgb(0x4F, 0xC1, 0xFF); // azul claro
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.EventHandler)]
    [Name(AspClassificationTypes.EventHandler + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class EventHandlerFormat : ClassificationFormatDefinition
    {
        public EventHandlerFormat()
        {
            DisplayName = "ASP Classic — Event Handler";
            ForegroundColor = Color.FromRgb(0xDC, 0xDC, 0xAA);
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.Variable)]
    [Name(AspClassificationTypes.Variable + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class VariableFormat : ClassificationFormatDefinition
    {
        public VariableFormat()
        {
            DisplayName = "ASP Classic — Variable";
            ForegroundColor = Color.FromRgb(0xD4, 0xD4, 0xD4); // cinza do operador "&"
        }
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = AspClassificationTypes.Delimiter)]
    [Name(AspClassificationTypes.Delimiter + ".Format")]
    [UserVisible(true)]
    [Order(Before = "Default Priority")]
    internal sealed class DelimiterFormat : ClassificationFormatDefinition
    {
        public DelimiterFormat()
        {
            DisplayName = "ASP Classic — Delimiter";
            ForegroundColor = Color.FromRgb(0x80, 0x80, 0x80);
        }
    }
}
