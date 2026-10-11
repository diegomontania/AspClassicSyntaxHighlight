using AspClassic.Core.Definitions;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class AspDefinitionsTests
    {
        [Fact]
        public void Carrega_EntradasComResumo()
        {
            var abs = AspDefinitions.Find("Abs");
            Assert.NotNull(abs);
            Assert.Equal("function", abs.Kind);
            Assert.Contains("absolute value", abs.Summary);
            Assert.Single(abs.Parameters);
            Assert.Equal("expr", abs.Parameters[0].Name);
        }

        [Fact]
        public void MembrosDeResponse_Existem()
        {
            var members = AspDefinitions.MembersOf("Response");
            Assert.Contains(members, m => m.Name == "Write");
            Assert.Contains(members, m => m.Name == "Redirect");
        }

        [Fact]
        public void IntrinsecosAutorados_ServerCompleto()
        {
            var members = AspDefinitions.MembersOf("Server");
            Assert.Contains(members, m => m.Name == "MapPath");
            Assert.Contains(members, m => m.Name == "CreateObject");
            Assert.Contains(members, m => m.Name == "HTMLEncode");
            Assert.Contains(members, m => m.Name == "URLEncode");
            Assert.Contains(members, m => m.Name == "Transfer");
            Assert.Contains(members, m => m.Name == "ScriptTimeout");
        }

        [Fact]
        public void IntrinsecosAutorados_SessionApplication()
        {
            Assert.Contains(AspDefinitions.MembersOf("Session"), m => m.Name == "Abandon");
            Assert.Contains(AspDefinitions.MembersOf("Application"), m => m.Name == "Lock");
            Assert.Contains(AspDefinitions.MembersOf("ObjectContext"), m => m.Name == "SetAbort");
            Assert.Contains(AspDefinitions.MembersOf("ASPError"), m => m.Name == "Line");
        }

        [Fact]
        public void Keywords_ComDocumentacao()
        {
            Assert.True(AspDefinitions.Keywords.Count >= 10);
            Assert.Contains(AspDefinitions.Keywords.Keys, k => k.Equals("On Error Resume Next", System.StringComparison.OrdinalIgnoreCase));
        }

        // --- C3, pela costura `FromJson` ---------------------------------------
        //
        // A tabela embutida nunca está corrompida, então o caminho do JSON
        // quebrado só se alcança injetando o texto. O bug: a exceção do Parse
        // subia de DENTRO do Lazy (que a cacheia e a relança para sempre) e o
        // vazio saía com índices nulos, estourando NRE em Find/MembersOf.

        [Fact]
        public void FromJson_JsonQuebrado_ViraVazioConsultavel()
        {
            var dados = AspDefinitions.FromJson("{ isto nao e json");

            Assert.Empty(dados.Entries);
            Assert.Empty(dados.Keywords);
            Assert.Empty(dados.Operators);
            Assert.Empty(dados.MemberCategories);
            Assert.Null(dados.Find("Abs"));
            Assert.Empty(dados.MembersOf("Response"));
        }

        // A mesma costura com JSON bom: o que o C3 usa é o caminho de verdade,
        // então ele também tem de continuar lendo entradas e mapas.
        [Fact]
        public void FromJson_JsonBom_LeEntradasEMapas()
        {
            const string json =
                "{\"entries\":[{\"name\":\"Abs\",\"kind\":\"function\"}," +
                "{\"name\":\"Write\",\"kind\":\"method\",\"className\":\"Response\"}]," +
                "\"keywords\":{\"dim\":\"declara\"},\"operators\":{\"mod\":\"resto\"}," +
                "\"memberCategories\":{\"Write\":\"action\"}}";

            var dados = AspDefinitions.FromJson(json);

            Assert.Equal(2, dados.Entries.Count);
            Assert.NotNull(dados.Find("abs"));              // índice por nome, case-insensitive
            Assert.Single(dados.MembersOf("response"));     // índice por classe
            Assert.Equal("declara", dados.Keywords["DIM"]);
            Assert.Equal("action", dados.MemberCategories["write"]);
        }
    }
}
