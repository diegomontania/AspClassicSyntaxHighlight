using System;
using System.Collections.Generic;
using AspClassic.Core.Lexing;

namespace AspClassic.Core.Coloring
{
    // Marco 1 fase 2: categorias de cor por token, mapa do documento
    // "asp-classic-support-mapa-de-cores-e-keywords" (seções 4/5/7 com as
    // correções da seção 9). O VSIX renderiza via classifier do buffer
    // visual (WebFormsProjection).
    public enum AspTokenCategory
    {
        None,
        ControlFlow,   // keyword.control: If Then Else For Next Do Loop...
        VbKeyword,     // storage.type: Dim Function Sub Call Set ...
        Modifier,      // storage.modifier: Private Public Default
        ConstantLanguage, // Empty False Nothing Null True
        Operator,      // Mod And Not Or Xor Is Eqv Imp
        VbString,
        StringEscape,  // "" dentro de string
        VbComment,
        VbNumber,
        AspDelimiter,
        FunctionName,  // entity.name.function: nome na definição
        AspObject,     // support.class: Request Response Server ...
        IntrinsicCollection, // Form QueryString Cookies ...
        IntrinsicMember,     // Write Redirect MapPath ... (só após ".")
        BuiltinFunction,     // support.function.vb: CStr UBound ...
        BuiltinConstant,     // vbCrLf vbTextCompare ...
        EventHandler,  // Session_OnStart Class_Initialize ...
    }

    public static class AspTokenCategorizer
    {
        private static readonly HashSet<string> ControlFlow = Set(
            "if", "then", "else", "elseif", "end", "while", "wend", "for", "to",
            "each", "in", "step", "case", "select", "do", "until", "loop",
            "next", "with", "exit");

        private static readonly HashSet<string> DeclarationKeywords = Set(
            "call", "class", "const", "dim", "redim", "function", "sub",
            "property", "set", "let", "get", "new", "randomize", "option",
            "explicit", "on", "error", "resume", "goto", "preserve", "stop");

        private static readonly HashSet<string> Modifiers = Set(
            "private", "public", "default", "byref", "byval");

        private static readonly HashSet<string> LanguageConstants = Set(
            "empty", "false", "nothing", "null", "true");

        private static readonly HashSet<string> OperatorWords = Set(
            "mod", "and", "not", "or", "xor", "is", "eqv", "imp");

        private static readonly HashSet<string> AspObjects = Set(
            "Application", "ObjectContext", "Request", "Response", "Server", "Session");

        private static readonly HashSet<string> IntrinsicCollections = Set(
            "Contents", "StaticObjects", "ClientCertificate", "Cookies", "Form",
            "QueryString", "ServerVariables");

        private static readonly HashSet<string> IntrinsicMembers = Set(
            "TotalBytes", "Buffer", "CacheControl", "Charset", "ContentType",
            "Expires", "ExpiresAbsolute", "IsClientConnected", "PICS", "Status",
            "ScriptTimeout", "CodePage", "LCID", "SessionID", "Timeout",
            "BinaryRead", "AddHeader", "AppendToLog", "BinaryWrite", "Clear",
            "End", "Flush", "Redirect", "Write", "CreateObject", "HTMLEncode",
            "MapPath", "URLEncode", "URLPathEncode", "Abandon", "Execute",
            "Transfer", "GetLastError", "Lock", "Unlock", "SetAbort",
            "SetComplete", "Remove", "RemoveAll", "Count", "Item", "Key",
            "ASPCode", "ASPDescription", "Category", "Column", "Description",
            "File", "Line", "Number", "Source", "GetFileName");

        private static readonly HashSet<string> BuiltinFunctions = Set(
            "Array", "Asc", "Atn", "CBool", "CByte", "CCur", "CDate", "CDbl",
            "Chr", "CInt", "CLng", "Cos", "CreateObject", "CSng", "CStr",
            "Date", "DateAdd", "DateDiff", "DatePart", "DateSerial", "DateValue",
            "Day", "Escape", "Eval", "Exp", "Filter", "FormatCurrency",
            "FormatDateTime", "FormatNumber", "FormatPercent", "GetLocale",
            "GetObject", "GetRef", "Hex", "Hour", "InputBox", "InStr",
            "InStrRev", "Int", "Fix", "IsArray", "IsDate", "IsEmpty", "IsNull",
            "IsNumeric", "IsObject", "Join", "LBound", "LCase", "Left", "Len",
            "LoadPicture", "Log", "LTrim", "RTrim", "Trim", "Mid", "Minute",
            "Month", "MonthName", "MsgBox", "Now", "Oct", "Replace", "RGB",
            "Right", "Rnd", "Round", "ScriptEngine", "ScriptEngineBuildVersion",
            "ScriptEngineMajorVersion", "ScriptEngineMinorVersion", "Second",
            "SetLocale", "Sgn", "Sin", "Space", "Split", "Sqr", "StrComp",
            "String", "StrReverse", "Tan", "Time", "Timer", "TimeSerial",
            "TimeValue", "TypeName", "UBound", "UCase", "Unescape", "VarType",
            "Weekday", "WeekdayName", "Year");

        private static readonly HashSet<string> BuiltinConstants = Set(
            "vbtrue", "vbfalse", "vbcr", "vbcrlf", "vbformfeed", "vblf",
            "vbnewline", "vbnullchar", "vbnullstring", "vbtab", "vbverticaltab",
            "vbbinarycompare", "vbtextcompare", "vbsunday", "vbmonday",
            "vbtuesday", "vbwednesday", "vbthursday", "vbfriday", "vbsaturday",
            "vbusesystemdayofweek", "vbfirstjan1", "vbfirstfourdays",
            "vbfirstfullweek", "vbgeneraldate", "vblongdate", "vbshortdate",
            "vblongtime", "vbshorttime", "vbobjecterror", "vbEmpty", "vbNull",
            "vbInteger", "vbLong", "vbSingle", "vbDouble", "vbCurrency",
            "vbDate", "vbString", "vbObject", "vbError", "vbBoolean",
            "vbVariant", "vbDataObject", "vbDecimal", "vbByte", "vbArray");

        private static readonly HashSet<string> EventHandlers = Set(
            "Application_OnEnd", "Application_OnStart", "OnTransactionAbort",
            "OnTransactionCommit", "Session_OnEnd", "Session_OnStart",
            "Class_Initialize", "Class_Terminate");

        private static HashSet<string> Set(params string[] words)
            => new HashSet<string>(words, StringComparer.OrdinalIgnoreCase);

        public static bool IsAspObject(string name)
            => name != null && AspObjects.Contains(name);

        public static AspTokenCategory Map(Token token)
        {
            if (token == null || token.Text == null) return AspTokenCategory.None;
            switch (token.Kind)
            {
                case TokenKind.Keyword:
                    if (ControlFlow.Contains(token.Text)) return AspTokenCategory.ControlFlow;
                    if (Modifiers.Contains(token.Text)) return AspTokenCategory.Modifier;
                    if (DeclarationKeywords.Contains(token.Text)) return AspTokenCategory.VbKeyword;
                    return AspTokenCategory.VbKeyword;
                case TokenKind.Identifier:
                    if (AspObjects.Contains(token.Text)) return AspTokenCategory.AspObject;
                    if (IntrinsicCollections.Contains(token.Text)) return AspTokenCategory.IntrinsicCollection;
                    if (BuiltinFunctions.Contains(token.Text)) return AspTokenCategory.BuiltinFunction;
                    if (BuiltinConstants.Contains(token.Text)) return AspTokenCategory.BuiltinConstant;
                    if (EventHandlers.Contains(token.Text)) return AspTokenCategory.EventHandler;
                    if (LanguageConstants.Contains(token.Text)) return AspTokenCategory.ConstantLanguage;
                    if (OperatorWords.Contains(token.Text)) return AspTokenCategory.Operator;
                    return AspTokenCategory.None;
                case TokenKind.String: return AspTokenCategory.VbString;
                case TokenKind.Comment: return AspTokenCategory.VbComment;
                case TokenKind.Number: return AspTokenCategory.VbNumber;
                case TokenKind.AspOpen:
                case TokenKind.AspClose: return AspTokenCategory.AspDelimiter;
                default: return AspTokenCategory.None;
            }
        }
    }
}
