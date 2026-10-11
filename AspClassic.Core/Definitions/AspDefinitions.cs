using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace AspClassic.Core.Definitions
{
    // Dados de IntelliSense (Marco 6): definições VBScript/ASP convertidas das
    // extensões de referência (MIT — atribuição no NOTICE) + intrínsecos ASP
    // autorados. Carregado uma vez do JSON embutido; imutável depois.
    public static class AspDefinitions
    {
        private static readonly Lazy<AspDefinitionsData> Lazy = new Lazy<AspDefinitionsData>(Load);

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

        public static AspDefinitionEntry Find(string name) => Lazy.Value.Find(name);

        public static IReadOnlyList<AspDefinitionEntry> MembersOf(string objectName) => Lazy.Value.MembersOf(objectName);

        /// <summary>
        /// Costura de teste do C3: a tabela embutida nunca está corrompida,
        /// então o caminho do JSON quebrado — que já foi bug, com a exceção
        /// subindo de dentro do Lazy, que a cacheia e a relança para sempre —
        /// só é alcançável injetando o texto. Nunca lança: degrada para
        /// <see cref="AspDefinitionsData.Empty"/>.
        /// </summary>
        public static AspDefinitionsData FromJson(string json) => AspDefinitionsData.FromJson(json);

        private static AspDefinitionsData Load()
        {
            // R8: tabela ilegível degrada para vazio, não derruba o editor.
            // Sem o try, a exceção do Parse subia de DENTRO do Lazy — que a
            // cacheia: todo acesso seguinte (Find, MembersOf, Entries)
            // relançava a mesma exceção, para sempre, até reiniciar o VS.
            try
            {
                var asm = typeof(AspDefinitions).GetTypeInfo().Assembly;
                using var stream = asm.GetManifestResourceStream("AspClassic.Core.Definitions.definitions.json");
                if (stream == null) return AspDefinitionsData.Empty;
                using var reader = new StreamReader(stream);
                return AspDefinitionsData.FromJson(reader.ReadToEnd());
            }
            catch
            {
                return AspDefinitionsData.Empty;
            }
        }
    }
}
