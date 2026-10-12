using System;
using System.Collections.Generic;
using AspClassic.Core.Definitions;
using AspClassic.Core.Lexing;
using AspClassic.Core.Model;

namespace AspClassic.Core.Coloring
{
    // Classificação rica por token, sobre o mapa de cores e keywords de
    // zbecknell/asp-classic-support (MIT — atribuição no NOTICE).
    //
    // Único dono da DECISÃO de cor: há UM passe context-aware e é aqui que
    // papel/categoria viram AspTokenCategory. O VOCABULÁRIO, porém, não mora
    // aqui: palavras-chave vêm de VbKeywords.RoleOf (a mesma tabela do lexer) e
    // membros/categorias vêm de AspDefinitions (o definitions.json que alimenta
    // o IntelliSense). Antes cada um desses dados tinha uma segunda cópia em
    // literais neste arquivo, e as duas podiam divergir em silêncio.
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
        // As palavras-chave NÃO moram aqui: o papel de cada uma vem de
        // VbKeywords.RoleOf, a mesma tabela que o lexer usa para decidir o que
        // é Keyword. Este arquivo só traduz papel -> cor, e por isso as listas
        // de literais de fluxo/declaração/modificador que existiam aqui
        // sumiram: eram uma segunda fonte do mesmo vocabulário.
        //
        // Constantes de linguagem e objetos/membros intrínsecos são categorias
        // PRÓPRIAS (não repetem palavra de lugar nenhum), então continuam aqui.
        private static readonly HashSet<string> LanguageConstants = Set(
            "empty", "false", "nothing", "null", "true");

        private static readonly HashSet<string> AspObjects = Set(
            "Application", "ObjectContext", "Request", "Response", "Server", "Session");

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

        // Membros com cor PRÓPRIA (coleção/ação), também da fonte: a categoria
        // é autorada em Definitions/src/member-categories.json e chega aqui já
        // traduzida. Antes eram dois HashSet de literais neste arquivo, e um
        // membro novo na fonte não virava coleção sem editá-los.
        //
        // ORDEM IMPORTA: inicializador estático roda na ordem do texto e
        // MemberCategory (chamada por BuildMembersAnywhere, abaixo) lê este
        // campo — então ele tem de vir ANTES das duas tabelas que dependem dele.
        private static readonly Dictionary<string, AspTokenCategory> MemberCategoryByName = BuildMemberCategoryByName();

        // Fonte única da LISTA de membros: o definitions.json, o mesmo dado que
        // o IntelliSense mostra. Aqui mora só a CATEGORIA — a decisão de cor —
        // de modo que acrescentar um membro à fonte já o colore, sem tocar
        // neste arquivo.
        private static readonly Dictionary<string, HashSet<string>> MembersByObject = BuildMembersByObject();

        // União dos membros de todos os objetos: um membro solto (fora do ponto)
        // ainda colore pelas listas de documentação.
        private static readonly Dictionary<string, AspTokenCategory> MembersAnywhere = BuildMembersAnywhere();

        private static HashSet<string> Set(params string[] words)
            => new HashSet<string>(words, StringComparer.OrdinalIgnoreCase);

        private static Dictionary<string, HashSet<string>> BuildMembersByObject()
        {
            var byObject = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var objectName in AspObjects)
            {
                var members = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in AspDefinitions.MembersOf(objectName))
                    members.Add(entry.Name);
                byObject[objectName] = members;
            }
            return byObject;
        }

        private static Dictionary<string, AspTokenCategory> BuildMemberCategoryByName()
        {
            var byName = new Dictionary<string, AspTokenCategory>(StringComparer.OrdinalIgnoreCase);
            foreach (var par in AspDefinitions.MemberCategories)
            {
                var categoria = CorDaCategoriaDeMembro(par.Value);
                // Categoria desconhecida (json à frente do código): o membro
                // continua colorindo como membro comum, em vez de sumir.
                if (categoria == AspTokenCategory.None) continue;
                byName[par.Key] = categoria;
            }
            return byName;
        }

        private static AspTokenCategory CorDaCategoriaDeMembro(string categoria)
        {
            if (string.Equals(categoria, "collection", StringComparison.OrdinalIgnoreCase))
                return AspTokenCategory.IntrinsicCollection;
            if (string.Equals(categoria, "action", StringComparison.OrdinalIgnoreCase))
                return AspTokenCategory.IntrinsicActionMember;
            return AspTokenCategory.None;
        }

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

        // Categoria do membro de objeto: coleção intrínseca, ação azul ou membro
        // comum. Usada pela tabela por objeto e pela união context-free.
        private static AspTokenCategory MemberCategory(string member)
            => MemberCategoryByName.TryGetValue(member, out var categoria)
                ? categoria
                : AspTokenCategory.IntrinsicMember;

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
                // As quatro palavras que abrem definição são fato do vocabulário
                // (VbKeywords.OpensDefinition), não literais soltos daqui.
                if (t.Kind == TokenKind.Identifier && i > 0
                    && tokens[i - 1].Kind == TokenKind.Keyword
                    && VbKeywords.OpensDefinition(tokens[i - 1].Text))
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
                    // Dim/To/ByVal/etc. chegam como Identifier — o papel vale
                    // para os dois.
                    switch (VbKeywords.RoleOf(token.Text))
                    {
                        case VbKeywordRole.ControlFlow: return AspTokenCategory.ControlFlow;
                        case VbKeywordRole.Modifier: return AspTokenCategory.Modifier;
                        case VbKeywordRole.Declaration: return AspTokenCategory.VbKeyword;
                    }
                    if (token.Kind == TokenKind.Keyword) return AspTokenCategory.VbKeyword;
                    if (AspObjects.Contains(token.Text)) return AspTokenCategory.AspObject;
                    // Coleção ou ação SOLTA (fora do ponto): a cor própria vem
                    // da fonte, como a do membro após ponto.
                    if (MemberCategoryByName.TryGetValue(token.Text, out var propria)) return propria;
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
