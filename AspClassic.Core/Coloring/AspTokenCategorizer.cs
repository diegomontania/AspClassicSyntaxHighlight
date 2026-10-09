using System;
using System.Collections.Generic;
using AspClassic.Core.Lexing;

namespace AspClassic.Core.Coloring
{
    // Marco 1: categorias de cor para os tokens do lexer (fallback do plano:
    // classifier nativo sobre os tokens). O VSIX classifica os trechos <% %>
    // com estas categorias e delega o HTML ao classifier nativo do WebTools.
    public enum AspTokenCategory
    {
        None,
        VbKeyword,   // If, Then, Function, Sub, For, Next, End, Dim, ...
        AspObject,   // Request, Response, Server, Session, Application, Err
        VbFunction,  // MsgBox, CStr, UBound, IsArray, Replace, ...
        VbString,    // "..." no trecho ASP
        VbComment,   // ' ou REM no trecho ASP
        VbNumber,    // inteiros/reais no trecho ASP
        AspDelimiter, // <% %> <%= %> <%@ %>
    }

    public static class AspTokenCategorizer
    {
        private static readonly HashSet<string> AspObjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Request", "Response", "Server", "Session", "Application", "Err",
            "ObjectContext", "ASPError",
        };

        private static readonly HashSet<string> VbFunctions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MsgBox", "InputBox", "CStr", "CInt", "CLng", "CSng", "CDbl", "CBool",
            "CDate", "CByte", "CCur", "CChar", "UCase", "LCase", "Trim", "LTrim",
            "RTrim", "Left", "Right", "Mid", "Len", "InStr", "InStrRev", "Replace",
            "Split", "Join", "Chr", "Asc", "Val", "Format", "FormatNumber",
            "FormatCurrency", "FormatPercent", "FormatDateTime", "IsArray",
            "IsNull", "IsEmpty", "IsObject", "IsNumeric", "IsDate", "TypeName",
            "VarType", "UBound", "LBound", "Array", "Round", "Int", "Fix", "Abs",
            "Sqr", "Exp", "Log", "Cos", "Sin", "Tan", "Atn", "Rnd", "Randomize",
            "Now", "Date", "Time", "Timer", "DateAdd", "DateDiff", "DatePart",
            "DateSerial", "DateValue", "TimeSerial", "TimeValue", "Year", "Month",
            "Day", "Hour", "Minute", "Second", "Weekday", "MonthName", "WeekdayName",
            "Hex", "Oct", "StrComp", "StrReverse", "String", "Space", "Filter",
            "CreateObject", "GetObject", "Eval", "Execute", "ExecuteGlobal",
            "LoadPicture", "RGB", "Shell", "ScriptEngine", "ScriptEngineBuildVersion",
            "ScriptEngineMajorVersion", "ScriptEngineMinorVersion",
        };

        public static AspTokenCategory Map(Token token)
        {
            if (token == null || token.Text == null) return AspTokenCategory.None;
            switch (token.Kind)
            {
                case TokenKind.Keyword: return AspTokenCategory.VbKeyword;
                case TokenKind.Identifier:
                    if (AspObjects.Contains(token.Text)) return AspTokenCategory.AspObject;
                    if (VbFunctions.Contains(token.Text)) return AspTokenCategory.VbFunction;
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
