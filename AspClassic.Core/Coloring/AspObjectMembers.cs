using System;
using System.Collections.Generic;

namespace AspClassic.Core.Coloring
{
    // Tabela de membros por objeto intrínseco (padronização de cores do
    // documento asp-classico-objetos-metodos-cores). O membro colore
    // context-free (listas do tipo "Request: BinaryRead TotalBytes") e a
    // regra do ponto CORRIGE por objeto: Request.Buffer não colore porque
    // Buffer não é membro do Request.
    // Exceções azuis: Write, Lock, Unlock (métodos de ação).
    internal static class AspObjectMembers
    {
        private static readonly HashSet<string> ActionMembers =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Write", "Lock", "Unlock" };

        private static readonly HashSet<string> CollectionMembers =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Contents", "StaticObjects", "ClientCertificate", "Cookies",
                "Form", "QueryString", "ServerVariables",
            };

        private static readonly Dictionary<string, HashSet<string>> ByObject =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Request"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "BinaryRead", "TotalBytes",
                    "ClientCertificate", "Cookies", "Form", "QueryString", "ServerVariables",
                },
                ["Response"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "AddHeader", "AppendToLog", "BinaryWrite", "Buffer", "CacheControl",
                    "Charset", "Clear", "CodePage", "ContentType", "End", "Expires",
                    "ExpiresAbsolute", "Flush", "IsClientConnected", "LCID", "PICS",
                    "Redirect", "Status", "Write", "Cookies",
                },
                ["Server"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "Execute", "GetLastError", "HTMLEncode", "MapPath", "ScriptTimeout",
                    "Transfer", "URLEncode", "URLPathEncode",
                },
                ["Session"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "Abandon", "CodePage", "LCID", "SessionID", "Timeout",
                    "Contents", "StaticObjects",
                },
                ["Application"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "Contents", "StaticObjects", "Lock", "Unlock",
                },
                ["ObjectContext"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "SetAbort", "SetComplete",
                },
            };

        private static readonly Dictionary<string, AspTokenCategory> AllMembers = BuildAll();

        private static Dictionary<string, AspTokenCategory> BuildAll()
        {
            var all = new Dictionary<string, AspTokenCategory>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in ByObject)
            {
                foreach (var member in pair.Value)
                {
                    if (all.ContainsKey(member)) continue;
                    AspTokenCategory category;
                    if (ActionMembers.Contains(member)) category = AspTokenCategory.IntrinsicActionMember;
                    else if (CollectionMembers.Contains(member)) category = AspTokenCategory.IntrinsicCollection;
                    else category = AspTokenCategory.IntrinsicMember;
                    all[member] = category;
                }
            }
            return all;
        }

        // Categoria context-free do membro (listas/documentação).
        public static bool TryGetAnywhere(string member, out AspTokenCategory category)
            => AllMembers.TryGetValue(member ?? "", out category);

        public static bool TryGet(string objectName, string member, out AspTokenCategory category)
        {
            category = AspTokenCategory.None;
            if (objectName == null || member == null) return false;
            if (!ByObject.TryGetValue(objectName, out var members) || !members.Contains(member))
                return false;
            if (ActionMembers.Contains(member)) category = AspTokenCategory.IntrinsicActionMember;
            else if (CollectionMembers.Contains(member)) category = AspTokenCategory.IntrinsicCollection;
            else category = AspTokenCategory.IntrinsicMember;
            return true;
        }

        public static bool IsKnownObject(string name)
            => name != null && ByObject.ContainsKey(name);
    }
}
