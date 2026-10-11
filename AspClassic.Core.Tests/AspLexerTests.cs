using AspClassic.Core.Lexing;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class AspLexerTests
    {
        private static IReadOnlyList<Token> Lex(string src) => new AspLexer(src).Tokenize().Tokens;

        // R4: <% tem precedência sobre tudo

        [Fact]
        public void AspOpen_DentroDeAtributoHtml_Reconhecido()
        {
            var t = Lex("<div data-x=\"<%\">");
            Assert.Contains(t, x => x.Kind == TokenKind.AspOpen);
        }

        [Fact]
        public void AspOpen_DentroDeComentarioHtml_Reconhecido()
        {
            var t = Lex("<!-- <% x -->");
            Assert.Contains(t, x => x.Kind == TokenKind.AspOpen);
        }

        [Fact]
        public void AposAspClose_KeywordsNaoSaoLexadas()
        {
            var t = Lex("<% %>End If");
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Keyword);
        }

        // Include directive

        [Fact]
        public void Include_Reconhecido()
        {
            var t = Lex("<!--#include file=\"a.asp\" -->");
            Assert.Contains(t, x => x.Kind == TokenKind.IncludeDirective);
        }

        [Fact]
        public void Include_CaseInsensitive()
        {
            var t = Lex("<!--#INCLUDE FILE=\"x\"-->");
            Assert.Contains(t, x => x.Kind == TokenKind.IncludeDirective);
        }

        [Fact]
        public void ComentarioHtmlComum_NaoEhInclude()
        {
            var t = Lex("<!-- normal -->");
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.IncludeDirective);
        }

        // Identificador após '.' nunca é palavra-chave (rs.Close, rs.End)

        [Fact]
        public void IdentificadorAposPonto_NaoEhKeyword()
        {
            var t = Lex("<% rs.End %>");
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Keyword);
            Assert.Contains(t, x => x.Kind == TokenKind.Identifier && x.Text == "end");
        }

        // String não cruza linha; conteúdo de string não fecha bloco (R5, decisão local: string vence)

        [Fact]
        public void String_ConsomeConteudoInclusiveAspClose()
        {
            var t = Lex("<% s = \"End If %>");
            Assert.Contains(t, x => x.Kind == TokenKind.String);
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.AspClose);
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Keyword);
        }

        // REM isolado inicia comentário; RemX não

        [Fact]
        public void RemIsolado_IniciaComentario()
        {
            var t = Lex("<% REM End If\n%>");
            Assert.Contains(t, x => x.Kind == TokenKind.Comment);
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Keyword);
            Assert.Contains(t, x => x.Kind == TokenKind.AspClose);
        }

        [Fact]
        public void RemComoIdentificador_NaoEhComentario()
        {
            var t = Lex("<% RemX = 1 %>");
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Comment);
            Assert.Contains(t, x => x.Kind == TokenKind.Identifier && x.Text == "remx");
        }

        // Contrato do vocabulário, como o do "resume": o ramo do REM no lexer
        // devolve Comment ANTES de consultar TokenKeywords, então uma entrada
        // "rem" no conjunto nunca é lida — código morto que parecia manter o
        // comentário funcionando. Se alguém a recolocar, este teste avisa.
        [Fact]
        public void Rem_NaoEhKeywordDoLexer()
        {
            Assert.DoesNotContain("rem", VbKeywords.TokenKeywords);
            var t = Lex("<% REM End If\n%>");
            Assert.Contains(t, x => x.Kind == TokenKind.Comment);
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Keyword);
        }

        // Continuação de linha (6.2 item 2)

        [Fact]
        public void ContinuacaoDeLinha_MarcaNewLine()
        {
            var t = Lex("<% If a Then _\nb %>");
            var nl = t.First(x => x.Kind == TokenKind.NewLine);
            Assert.True(nl.IsContinuation);
        }

        // <script> (R6)

        [Fact]
        public void ScriptRunatServer_VbscriptPorPadrao()
        {
            var t = Lex("<script runat=\"server\">\nIf x Then\nEnd If\n</script>");
            Assert.Contains(t, x => x.Kind == TokenKind.Keyword && x.Text == "if");
        }

        [Fact]
        public void ScriptRunatServer_LanguageJavascript()
        {
            var t = Lex("<script runat=\"server\" language=\"javascript\">\nIf x Then\n</script>");
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Keyword);
        }

        // `jscript` é o outro nome do JS de servidor no legado: o roteamento já
        // existia (AspLexer.cs:294), mas só `javascript` tinha teste.
        [Fact]
        public void ScriptRunatServer_LanguageJscript()
        {
            var t = Lex("<script runat=\"server\" language=\"jscript\">\nIf x Then\n</script>");
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Keyword);
        }

        [Fact]
        public void ScriptCliente_LanguageVbscript()
        {
            var t = Lex("<script language=\"vbscript\">\nIf x Then\n</script>");
            Assert.Contains(t, x => x.Kind == TokenKind.Keyword && x.Text == "if");
        }

        [Fact]
        public void ScriptCliente_SemLanguage_AssumeJs()
        {
            var t = Lex("<script>\nIf x Then\n</script>");
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Keyword);
        }

        [Fact]
        public void AspDentroDeScriptServer_AbreAsp()
        {
            var t = Lex("<script runat=\"server\">\n<%= x %>\n</script>");
            Assert.Contains(t, x => x.Kind == TokenKind.AspOpen);
        }

        [Fact]
        public void FimDeScript_EncerraModo()
        {
            var t = Lex("<script runat=\"server\">\n</script>\nEnd If");
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Keyword);
        }
    }
}
