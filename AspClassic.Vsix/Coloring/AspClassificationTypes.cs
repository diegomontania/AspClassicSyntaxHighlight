using System.ComponentModel.Composition;
using AspClassic.Core.Coloring;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Coloring
{
    // Tipos de classificação ricos (mapa de zbecknell/asp-classic-support): cada um
    // herda de um tipo predefinido para respeitar os temas. Os nomes vêm do
    // Core (AspTokenCategoryNames) — uma categoria nova se define num lugar só.
    internal static class AspClassificationTypes
    {
        public const string KeywordControl = AspTokenCategoryNames.KeywordControl;
        public const string KeywordDeclaration = AspTokenCategoryNames.KeywordDeclaration;
        public const string KeywordModifier = AspTokenCategoryNames.KeywordModifier;
        public const string ConstantLanguage = AspTokenCategoryNames.ConstantLanguage;
        public const string Operator = AspTokenCategoryNames.Operator;
        public const string VbString = AspTokenCategoryNames.VbString;
        public const string VbComment = AspTokenCategoryNames.VbComment;
        public const string VbNumber = AspTokenCategoryNames.VbNumber;
        public const string FunctionName = AspTokenCategoryNames.FunctionName;
        public const string IntrinsicObject = AspTokenCategoryNames.IntrinsicObject;
        public const string IntrinsicCollection = AspTokenCategoryNames.IntrinsicCollection;
        public const string IntrinsicMember = AspTokenCategoryNames.IntrinsicMember;
        public const string IntrinsicActionMember = AspTokenCategoryNames.IntrinsicActionMember;
        public const string BuiltinFunction = AspTokenCategoryNames.BuiltinFunction;
        public const string BuiltinConstant = AspTokenCategoryNames.BuiltinConstant;
        public const string EventHandler = AspTokenCategoryNames.EventHandler;
        public const string Variable = AspTokenCategoryNames.Variable;
        public const string Delimiter = AspTokenCategoryNames.Delimiter;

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
