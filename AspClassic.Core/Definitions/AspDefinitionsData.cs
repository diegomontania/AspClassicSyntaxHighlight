using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace AspClassic.Core.Definitions
{
    // O que o JSON de definições vira depois de lido: entradas, mapas e os
    // índices de consulta (por nome e por classe).
    //
    // É público por ser a COSTURA do C3: a tabela embutida nunca está
    // corrompida, então o caminho do JSON quebrado — que já foi bug, com a
    // exceção subindo de dentro do Lazy, que a cacheia e a relança para sempre
    // — só é alcançável injetando o texto. Publicar a conversão foi a
    // alternativa escolhida em vez de `InternalsVisibleTo` no Core.
    public sealed class AspDefinitionsData
    {
        private static readonly IReadOnlyDictionary<string, string> SemMapa =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Vazio tem de ser CONSULTÁVEL: o vazio antigo deixava ByName/ByClass
        // nulos, e Find/MembersOf estouravam NRE sobre eles.
        public static readonly AspDefinitionsData Empty =
            new AspDefinitionsData(Array.Empty<AspDefinitionEntry>(), SemMapa, SemMapa, SemMapa);

        private readonly IReadOnlyDictionary<string, AspDefinitionEntry> _byName;
        private readonly IReadOnlyDictionary<string, IReadOnlyList<AspDefinitionEntry>> _byClass;

        private AspDefinitionsData(
            IReadOnlyList<AspDefinitionEntry> entries,
            IReadOnlyDictionary<string, string> keywords,
            IReadOnlyDictionary<string, string> operators,
            IReadOnlyDictionary<string, string> memberCategories)
        {
            Entries = entries;
            Keywords = keywords;
            Operators = operators;
            MemberCategories = memberCategories;
            _byName = entries
                .Where(e => e.ClassName == null)
                .GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            _byClass = entries
                .Where(e => e.ClassName != null)
                .GroupBy(e => e.ClassName, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<AspDefinitionEntry>)g.ToList(),
                    StringComparer.OrdinalIgnoreCase);
        }

        public IReadOnlyList<AspDefinitionEntry> Entries { get; }
        public IReadOnlyDictionary<string, string> Keywords { get; }
        public IReadOnlyDictionary<string, string> Operators { get; }
        public IReadOnlyDictionary<string, string> MemberCategories { get; }

        public AspDefinitionEntry Find(string name)
            => name != null && _byName.TryGetValue(name, out var e) ? e : null;

        public IReadOnlyList<AspDefinitionEntry> MembersOf(string objectName)
            => objectName != null && _byClass.TryGetValue(objectName, out var list)
                ? list
                : Array.Empty<AspDefinitionEntry>();

        /// <summary>
        /// Tabela a partir do JSON. NUNCA lança: JSON quebrado degrada para
        /// <see cref="Empty"/> (R8) — é o caminho que a tabela embutida
        /// corrompida seguiria.
        /// </summary>
        public static AspDefinitionsData FromJson(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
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

                return new AspDefinitionsData(
                    entries, ReadMap(root, "keywords"), ReadMap(root, "operators"), ReadMap(root, "memberCategories"));
            }
            catch
            {
                return Empty;
            }
        }

        private static string Get(JsonElement e, string prop)
            => e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static IReadOnlyDictionary<string, string> ReadMap(JsonElement root, string prop)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty(prop, out var obj))
            {
                foreach (var p in obj.EnumerateObject())
                    map[p.Name] = p.Value.GetString();
            }
            return map;
        }
    }
}
