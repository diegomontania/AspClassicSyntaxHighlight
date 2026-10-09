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
    }
}
