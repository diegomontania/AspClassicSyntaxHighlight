using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace AspClassic.Core.Definitions
{
    // Dados de IntelliSense (Marco 6): definições VBScript/ASP convertidas das
    // extensões de referência (MIT — atribuição no NOTICE) + intrínsecos ASP
    // autorados. Carregado uma vez do JSON embutido; imutável depois.
    public static class AspDefinitions
    {
        private static readonly Lazy<Data> Lazy = new Lazy<Data>(Load);

        public static IReadOnlyList<AspDefinitionEntry> Entries => Lazy.Value.Entries;
        public static IReadOnlyDictionary<string, string> Keywords => Lazy.Value.Keywords;
        public static IReadOnlyDictionary<string, string> Operators => Lazy.Value.Operators;

        /// <summary>
        /// Categoria de COR de um membro de objeto intrínseco, por nome:
        /// "collection" ou "action". É o mesmo dado para todo objeto que
        /// declare o membro (a lista de cores é por nome, não por dono), e
        /// vem autorado em Definitions/src/member-categories.json — não é
        /// derivável da assinatura.
        /// </summary>
        public static IReadOnlyDictionary<string, string> MemberCategories => Lazy.Value.MemberCategories;

        public static AspDefinitionEntry Find(string name)
        {
            if (name == null) return null;
            return Lazy.Value.ByName.TryGetValue(name, out var e) ? e : null;
        }

        public static IReadOnlyList<AspDefinitionEntry> MembersOf(string objectName)
        {
            if (objectName == null) return Array.Empty<AspDefinitionEntry>();
            return Lazy.Value.ByClass.TryGetValue(objectName, out var list)
                ? list
                : Array.Empty<AspDefinitionEntry>();
        }

        private static Data Load()
        {
            // R8: tabela ilegível degrada para vazio, não derruba o editor.
            // Sem o try, a exceção do Parse subia de DENTRO do Lazy — que a
            // cacheia: todo acesso seguinte (Find, MembersOf, Entries)
            // relançava a mesma exceção, para sempre, até reiniciar o VS.
            try
            {
                var asm = typeof(AspDefinitions).GetTypeInfo().Assembly;
                using var stream = asm.GetManifestResourceStream("AspClassic.Core.Definitions.definitions.json");
                if (stream == null) return Vazio();
                using var reader = new StreamReader(stream);
                using var doc = JsonDocument.Parse(reader.ReadToEnd());
                var root = doc.RootElement;

                var entries = new List<AspDefinitionEntry>();
                foreach (var item in root.GetProperty("entries").EnumerateArray())
                {
                    var entry = new AspDefinitionEntry
                    {
                        Name = Get(item, "name"),
                        Kind = Get(item, "kind"),
                        Signature = Get(item, "signature"),
                        Summary = Get(item, "summary"),
                        ClassName = Get(item, "className"),
                    };
                    if (item.TryGetProperty("parameters", out var ps))
                    {
                        foreach (var p in ps.EnumerateArray())
                            entry.Parameters.Add(new AspParameter { Name = Get(p, "name"), Doc = Get(p, "doc") });
                    }
                    entries.Add(entry);
                }

                var keywords = ReadMap(root, "keywords");
                var operators = ReadMap(root, "operators");
                var memberCategories = ReadMap(root, "memberCategories");
                var byName = entries
                    .Where(e => e.ClassName == null)
                    .GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                var byClass = entries
                    .Where(e => e.ClassName != null)
                    .GroupBy(e => e.ClassName, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        g => g.Key,
                        g => (IReadOnlyList<AspDefinitionEntry>)g.ToList(),
                        StringComparer.OrdinalIgnoreCase);

                return new Data { Entries = entries, Keywords = keywords, Operators = operators, MemberCategories = memberCategories, ByName = byName, ByClass = byClass };
            }
            catch
            {
                return Vazio();
            }
        }

        // Todos os campos preenchidos, inclusive os índices: o vazio antigo
        // deixava ByName/ByClass nulos, e Find/MembersOf estouravam NRE sobre
        // eles. Vazio tem de ser consultável.
        private static Data Vazio() => new Data
        {
            Entries = Array.Empty<AspDefinitionEntry>(),
            Keywords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            Operators = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            MemberCategories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            ByName = new Dictionary<string, AspDefinitionEntry>(StringComparer.OrdinalIgnoreCase),
            ByClass = new Dictionary<string, IReadOnlyList<AspDefinitionEntry>>(StringComparer.OrdinalIgnoreCase),
        };

        private static string Get(JsonElement e, string prop)
            => e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static Dictionary<string, string> ReadMap(JsonElement root, string prop)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty(prop, out var obj))
            {
                foreach (var p in obj.EnumerateObject())
                    map[p.Name] = p.Value.GetString();
            }
            return map;
        }

        private sealed class Data
        {
            public IReadOnlyList<AspDefinitionEntry> Entries;
            public IReadOnlyDictionary<string, string> Keywords;
            public IReadOnlyDictionary<string, string> Operators;
            public IReadOnlyDictionary<string, string> MemberCategories;
            public IReadOnlyDictionary<string, AspDefinitionEntry> ByName;
            public IReadOnlyDictionary<string, IReadOnlyList<AspDefinitionEntry>> ByClass;
        }
    }
}
