using System;
using System.Collections.Generic;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;

namespace AspClassic.Core.Coloring
{
    // Classificação rica por token (mapa do documento asp-classic-support,
    // seções 4/5/7, com as correções da seção 9).
    //
    // Único dono da decisão de cor: o vocabulário (palavras-chave, funções
    // internas, objetos intrínsecos e seus membros) é detalhe privado deste
    // módulo, e há UM passe context-aware. Antes a decisão vivia em dois
    // passes (AspTokenCategorizer context-free + correção posicional aqui) com
    // AspObjectMembers como terceira fonte; entender por que "Request.Buffer"
    // não colore exigia três arquivos.
    //
    // Regra do ponto, num só lugar: identificador com IsDotAdjacent depois de
    // identificador conhecido como objeto intrínseco usa a tabela POR OBJETO,
    // que corrige o contexto; fora dela, o membro solto ainda colore pelas
    // listas de documentação.
    public sealed class ClassifiedToken
    {
        public ClassifiedToken(int start, int length, AspTokenCategory category)
        {
            Start = start;
            Length = length;
            Category = category;
        }

        public int Start { get; }
        public int Length { get; }
        public AspTokenCategory Category { get; }
    }

    public static class AspTokenClassifier
    {
        private static readonly HashSet<string> ControlFlow = Set(
            "if", "then", "else", "elseif", "end", "while", "wend", "for", "to",
            "each", "in", "step", "case", "select", "do", "until", "loop",
            "next", "with", "exit");

        private static readonly HashSet<string> DeclarationKeywords = Set(
            "call", "class", "const", "dim", "redim", "function", "sub",
            "property", "set", "let", "get", "new", "randomize", "option",
            "explicit", "on", "error", VbKeywords.Resume, "goto", "preserve", "stop",
            // palavras reservadas azuis (tipos e operadores-palavra)
            "as", "boolean", "byte", "currency", "debug", "double", "enum",
            "event", "implements", "integer", "long", "lset", "raiseevent",
            "rset", "shared", "single", "type", "variant",
            "and", "eqv", "imp", "is", "like", "mod", "not", "or", "typeof", "xor");

        private static readonly HashSet<string> Modifiers = Set(
            "private", "public", "default", "byref", "byval");

        private static readonly HashSet<string> LanguageConstants = Set(
            "empty", "false", "nothing", "null", "true");

        private static readonly HashSet<string> AspObjects = Set(
            "Application", "ObjectContext", "Request", "Response", "Server", "Session");

        private static readonly HashSet<string> IntrinsicCollections = Set(
            "Contents", "StaticObjects", "ClientCertificate", "Cookies", "Form",
            "QueryString", "ServerVariables");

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

        // Membros por objeto intrínseco (padronização do documento
        // asp-classico-objetos-metodos-cores). Exceções azuis: os métodos de
        // ação Write, Lock e Unlock.
        private static readonly HashSet<string> ActionMembers = Set("Write", "Lock", "Unlock");

        private static readonly Dictionary<string, HashSet<string>> MembersByObject =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Request"] = Set(
                    "BinaryRead", "TotalBytes",
                    "ClientCertificate", "Cookies", "Form", "QueryString", "ServerVariables"),
                ["Response"] = Set(
                    "AddHeader", "AppendToLog", "BinaryWrite", "Buffer", "CacheControl",
                    "Charset", "Clear", "CodePage", "ContentType", "End", "Expires",
                    "ExpiresAbsolute", "Flush", "IsClientConnected", "LCID", "PICS",
                    "Redirect", "Status", "Write", "Cookies"),
                ["Server"] = Set(
                    "Execute", "GetLastError", "HTMLEncode", "MapPath", "ScriptTimeout",
                    "Transfer", "URLEncode", "URLPathEncode"),
                ["Session"] = Set(
                    "Abandon", "CodePage", "LCID", "SessionID", "Timeout",
                    "Contents", "StaticObjects"),
                ["Application"] = Set("Contents", "StaticObjects", "Lock", "Unlock"),
                ["ObjectContext"] = Set("SetAbort", "SetComplete"),
            };

        // União dos membros de todos os objetos: um membro solto (fora do ponto)
        // ainda colore pelas listas de documentação.
        private static readonly Dictionary<string, AspTokenCategory> MembersAnywhere = BuildMembersAnywhere();

        private static HashSet<string> Set(params string[] words)
            => new HashSet<string>(words, StringComparer.OrdinalIgnoreCase);

        private static Dictionary<string, AspTokenCategory> BuildMembersAnywhere()
        {
            var all = new Dictionary<string, AspTokenCategory>(StringComparer.OrdinalIgnoreCase);
            foreach (var members in MembersByObject.Values)
            {
                foreach (var member in members)
                {
                    if (all.ContainsKey(member)) continue;
                    all[member] = MemberCategory(member);
                }
            }
            return all;
        }

        // Categoria do membro de objeto: coleções intrínsecas, ações azuis ou
        // membro comum. Usada pela tabela por objeto e pela união context-free.
        private static AspTokenCategory MemberCategory(string member)
        {
            if (ActionMembers.Contains(member)) return AspTokenCategory.IntrinsicActionMember;
            if (IntrinsicCollections.Contains(member)) return AspTokenCategory.IntrinsicCollection;
            return AspTokenCategory.IntrinsicMember;
        }

        public static IReadOnlyList<ClassifiedToken> Classify(ParseResult parse, string text)
        {
            var result = new List<ClassifiedToken>();
            if (parse == null) return result;
            var tokens = parse.Tokens;

            for (int i = 0; i < tokens.Count; i++)
            {
                var t = tokens[i];
                var category = MapToken(t);

                // Nome de função/sub na definição (contexto: keyword anterior).
                if (t.Kind == TokenKind.Identifier && i > 0
                    && tokens[i - 1].Kind == TokenKind.Keyword
                    && (tokens[i - 1].Text.Equals("function", StringComparison.OrdinalIgnoreCase)
                        || tokens[i - 1].Text.Equals("sub", StringComparison.OrdinalIgnoreCase)
                        || tokens[i - 1].Text.Equals("class", StringComparison.OrdinalIgnoreCase)
                        || tokens[i - 1].Text.Equals("property", StringComparison.OrdinalIgnoreCase)))
                {
                    category = AspTokenCategory.FunctionName;
                }

                // Chamada de função criada pelo desenvolvedor: identificador
                // SEM categoria própria seguido de "(" adjacente
                // (entity.name.function do .vbs). Intrínsecos mantêm a sua cor.
                if (t.Kind == TokenKind.Identifier
                    && category == AspTokenCategory.None
                    && text != null && t.End < text.Length && text[t.End] == '(')
                {
                    category = AspTokenCategory.FunctionName;
                }

                // Membro após "." do objeto dono: o lexer marca IsDotAdjacent
                // (não emite token para o ponto). A tabela por objeto CORRIGE o
                // context-free.
                if (t.Kind == TokenKind.Identifier && t.IsDotAdjacent && i > 0
                    && tokens[i - 1].Kind == TokenKind.Identifier)
                {
                    var objName = tokens[i - 1].Text;
                    if (MembersByObject.TryGetValue(objName, out var members))
                    {
                        category = members.Contains(t.Text)
                            ? MemberCategory(t.Text)
                            : AspTokenCategory.None; // não pertence a este objeto
                    }
                }

                // Identificador comum que sobrou: variável (cinza). Só existe
                // em modo ASP — o lexer não tokeniza texto HTML.
                if (t.Kind == TokenKind.Identifier && category == AspTokenCategory.None)
                {
                    category = AspTokenCategory.Variable;
                }

                result.Add(new ClassifiedToken(t.Start, t.Length, category));
            }
            return result;
        }

        // Categoria do token isolado, sem contexto. Contexto (ponto, parêntese,
        // definição) é resolvido em Classify.
        private static AspTokenCategory MapToken(Token token)
        {
            if (token == null) return AspTokenCategory.None;
            switch (token.Kind)
            {
                // Estes tipos vêm sem Text no lexer — antes do guard de Text.
                case TokenKind.String: return AspTokenCategory.VbString;
                case TokenKind.Comment: return AspTokenCategory.VbComment;
                case TokenKind.Number: return AspTokenCategory.VbNumber;
                case TokenKind.AspOpen:
                case TokenKind.AspClose: return AspTokenCategory.AspDelimiter;
            }
            if (token.Text == null) return AspTokenCategory.None;
            switch (token.Kind)
            {
                case TokenKind.Keyword:
                case TokenKind.Identifier:
                    // O lexer só tokeniza como keyword os blocos estruturais;
                    // Dim/To/ByVal/etc. chegam como Identifier — os mesmos
                    // conjuntos valem para os dois.
                    if (ControlFlow.Contains(token.Text)) return AspTokenCategory.ControlFlow;
                    if (Modifiers.Contains(token.Text)) return AspTokenCategory.Modifier;
                    if (DeclarationKeywords.Contains(token.Text)) return AspTokenCategory.VbKeyword;
                    if (token.Kind == TokenKind.Keyword) return AspTokenCategory.VbKeyword;
                    if (AspObjects.Contains(token.Text)) return AspTokenCategory.AspObject;
                    if (IntrinsicCollections.Contains(token.Text)) return AspTokenCategory.IntrinsicCollection;
                    if (BuiltinFunctions.Contains(token.Text)) return AspTokenCategory.BuiltinFunction;
                    if (BuiltinConstants.Contains(token.Text)) return AspTokenCategory.BuiltinConstant;
                    if (EventHandlers.Contains(token.Text)) return AspTokenCategory.EventHandler;
                    if (LanguageConstants.Contains(token.Text)) return AspTokenCategory.ConstantLanguage;
                    if (MembersAnywhere.TryGetValue(token.Text, out var memberCategory)) return memberCategory;
                    return AspTokenCategory.None;
                default: return AspTokenCategory.None;
            }
        }
    }
}
