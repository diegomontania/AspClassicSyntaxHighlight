using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Coloring
{
    // Tipos de classificação ricos (documento asp-classic-support §7): cada um
    // herda de um tipo predefinido para respeitar os temas.
    internal static class AspClassificationTypes
    {
        public const string KeywordControl = "AspClassic.KeywordControl";
        public const string KeywordDeclaration = "AspClassic.KeywordDeclaration";
        public const string KeywordModifier = "AspClassic.KeywordModifier";
        public const string ConstantLanguage = "AspClassic.ConstantLanguage";
        public const string Operator = "AspClassic.Operator";
        public const string VbString = "AspClassic.String";
        public const string VbComment = "AspClassic.Comment";
        public const string VbNumber = "AspClassic.Number";
        public const string FunctionName = "AspClassic.FunctionName";
        public const string IntrinsicObject = "AspClassic.IntrinsicObject";
        public const string IntrinsicCollection = "AspClassic.IntrinsicCollection";
        public const string IntrinsicMember = "AspClassic.IntrinsicMember";
        public const string IntrinsicActionMember = "AspClassic.IntrinsicActionMember";
        public const string BuiltinFunction = "AspClassic.BuiltinFunction";
        public const string BuiltinConstant = "AspClassic.BuiltinConstant";
        public const string EventHandler = "AspClassic.EventHandler";
        public const string Variable = "AspClassic.Variable";
        public const string Delimiter = "AspClassic.Delimiter";

        [Export] [Name(KeywordControl)] [BaseDefinition("keyword")]
        internal static ClassificationTypeDefinition KeywordControlType = null;

        [Export] [Name(KeywordDeclaration)] [BaseDefinition("keyword")]
        internal static ClassificationTypeDefinition KeywordDeclarationType = null;

        [Export] [Name(KeywordModifier)] [BaseDefinition("keyword")]
        internal static ClassificationTypeDefinition KeywordModifierType = null;

        [Export] [Name(ConstantLanguage)] [BaseDefinition("keyword")]
        internal static ClassificationTypeDefinition ConstantLanguageType = null;

        [Export] [Name(Operator)] [BaseDefinition("operator")]
        internal static ClassificationTypeDefinition OperatorType = null;

        [Export] [Name(VbString)] [BaseDefinition("string")]
        internal static ClassificationTypeDefinition VbStringType = null;

        [Export] [Name(VbComment)] [BaseDefinition("comment")]
        internal static ClassificationTypeDefinition VbCommentType = null;

        [Export] [Name(VbNumber)] [BaseDefinition("number")]
        internal static ClassificationTypeDefinition VbNumberType = null;

        [Export] [Name(FunctionName)] [BaseDefinition("identifier")]
        internal static ClassificationTypeDefinition FunctionNameType = null;

        [Export] [Name(IntrinsicObject)] [BaseDefinition("identifier")]
        internal static ClassificationTypeDefinition IntrinsicObjectType = null;

        [Export] [Name(IntrinsicCollection)] [BaseDefinition("identifier")]
        internal static ClassificationTypeDefinition IntrinsicCollectionType = null;

        [Export] [Name(IntrinsicMember)] [BaseDefinition("identifier")]
        internal static ClassificationTypeDefinition IntrinsicMemberType = null;

        [Export] [Name(IntrinsicActionMember)] [BaseDefinition("identifier")]
        internal static ClassificationTypeDefinition IntrinsicActionMemberType = null;

        [Export] [Name(BuiltinFunction)] [BaseDefinition("identifier")]
        internal static ClassificationTypeDefinition BuiltinFunctionType = null;

        [Export] [Name(BuiltinConstant)] [BaseDefinition("identifier")]
        internal static ClassificationTypeDefinition BuiltinConstantType = null;

        [Export] [Name(EventHandler)] [BaseDefinition("identifier")]
        internal static ClassificationTypeDefinition EventHandlerType = null;

        [Export] [Name(Variable)] [BaseDefinition("identifier")]
        internal static ClassificationTypeDefinition VariableType = null;

        [Export] [Name(Delimiter)] [BaseDefinition("plain text")]
        internal static ClassificationTypeDefinition DelimiterType = null;
    }
}
