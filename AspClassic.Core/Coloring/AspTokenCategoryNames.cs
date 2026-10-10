using System;

namespace AspClassic.Core.Coloring
{
    /// <summary>
    /// Fonte única dos nomes de tipo de classificação ricos. O Vsix deriva
    /// suas consts daqui (const de outra assembly é compile-time constant,
    /// então serve em atributos [Name]) e o switch categoria→tipo deixa de
    /// existir.
    /// </summary>
    public static class AspTokenCategoryNames
    {
        public const string Prefix = "AspClassic.";

        public const string KeywordControl = Prefix + "KeywordControl";
        public const string KeywordDeclaration = Prefix + "KeywordDeclaration";
        public const string KeywordModifier = Prefix + "KeywordModifier";
        public const string ConstantLanguage = Prefix + "ConstantLanguage";
        public const string Operator = Prefix + "Operator";
        public const string VbString = Prefix + "String";
        public const string VbComment = Prefix + "Comment";
        public const string VbNumber = Prefix + "Number";
        public const string FunctionName = Prefix + "FunctionName";
        public const string IntrinsicObject = Prefix + "IntrinsicObject";
        public const string IntrinsicCollection = Prefix + "IntrinsicCollection";
        public const string IntrinsicMember = Prefix + "IntrinsicMember";
        public const string IntrinsicActionMember = Prefix + "IntrinsicActionMember";
        public const string BuiltinFunction = Prefix + "BuiltinFunction";
        public const string BuiltinConstant = Prefix + "BuiltinConstant";
        public const string EventHandler = Prefix + "EventHandler";
        public const string Variable = Prefix + "Variable";
        public const string Delimiter = Prefix + "Delimiter";

        /// <summary>
        /// Nome do tipo de classificação da categoria, ou null quando a
        /// categoria não é renderizada (None; StringEscape é órfã — definida
        /// no enum, nunca emitida pelo lexer).
        /// </summary>
        public static string TypeNameFor(AspTokenCategory category)
        {
            switch (category)
            {
                case AspTokenCategory.ControlFlow: return KeywordControl;
                case AspTokenCategory.VbKeyword: return KeywordDeclaration;
                case AspTokenCategory.Modifier: return KeywordModifier;
                case AspTokenCategory.ConstantLanguage: return ConstantLanguage;
                // Operator nunca é emitida pelo lexer hoje (o mapa de cores
                // prevê a cor; a classificação de operador ainda não existe) —
                // coberta por teste para o fio estar pronto quando ela vier.
                case AspTokenCategory.Operator: return Operator;
                case AspTokenCategory.VbString: return VbString;
                case AspTokenCategory.VbComment: return VbComment;
                case AspTokenCategory.VbNumber: return VbNumber;
                case AspTokenCategory.FunctionName: return FunctionName;
                case AspTokenCategory.AspObject: return IntrinsicObject;
                case AspTokenCategory.IntrinsicCollection: return IntrinsicCollection;
                case AspTokenCategory.IntrinsicMember: return IntrinsicMember;
                case AspTokenCategory.IntrinsicActionMember: return IntrinsicActionMember;
                case AspTokenCategory.BuiltinFunction: return BuiltinFunction;
                case AspTokenCategory.BuiltinConstant: return BuiltinConstant;
                case AspTokenCategory.EventHandler: return EventHandler;
                case AspTokenCategory.Variable: return Variable;
                case AspTokenCategory.AspDelimiter: return Delimiter;
                default: return null;
            }
        }
    }
}
