using AspClassic.Core.Lexing;
using AspClassic.Core.Model;
using AspClassic.Core.Structure;
using Xunit;

namespace AspClassic.Core.Tests
{
    public class StructureBuilderTests
    {
        private static Region[] Regions(string src)
        {
            return AspParser.Parse(src).Regions.OrderBy(r => r.Start).ThenBy(r => r.End).ToArray();
        }

        private static void AssertRegions(string src, params (BlockKind kind, int startLine, int endLine)[] expected)
        {
            var actual = Regions(src);
            Assert.Equal(expected.Length, actual.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i].kind, actual[i].Kind);
                Assert.Equal(expected[i].startLine, actual[i].StartLine);
                Assert.Equal(expected[i].endLine, actual[i].EndLine);
            }
        }

        // 6.2 item 1: If de uma linha não abre bloco

        // A diretiva #Region NÃO vira região nativa (BlockKind não tem Region, e
        // o lexer só olha "#" para <!--#include-->): quem colapsa #Region são os
        // marcadores TextMate de AspClassic.Vsix/Grammars/asp.configuration.json.
        // Este teste é o par do AspGrammarConfigTests do Vsix — se o tagger
        // passar a cobrir a diretiva, a configuração vira fonte DUPLICADA de
        // colapso e alguém tem de decidir quem fica.
        [Fact]
        public void DiretivaRegion_NaoViraRegiaoNativa()
        {
            var parse = AspParser.Parse("<%\n#Region Um\nSub A()\nEnd Sub\n#End Region\n%>");

            // Só o Sub: as duas linhas da diretiva não abrem nem fecham nada.
            AssertRegions(
                "<%\n#Region Um\nSub A()\nEnd Sub\n#End Region\n%>",
                (BlockKind.Sub, 3, 4));
            Assert.DoesNotContain(parse.AllRegions, r => r.StartLine == 2 || r.EndLine == 5);
        }

        [Fact]
        public void OnErrorResumeNext_NaoFechaFor()
        {
            // "Next" da frase "On Error Resume Next" não pode fechar For
            // (o recovery desempilhava até o For e destruía os blocos pais).
            AssertRegions("<% Sub S()\nOn Error Resume Next\nEnd Sub %>", (BlockKind.Sub, 1, 3));
        }

        // Contrato do vocabulário (candidato 4 do review): "resume" tem UM dono.
        // Se alguém adicionar "resume" a TokenKeywords, o lexer o emite como
        // Keyword e o guard do StructureBuilder (que olha o token anterior)
        // para de reconhecê-lo — a guarda morre em silêncio. Este teste falha
        // nesse momento, em vez de deixar o outlining quebrar depois.
        [Fact]
        public void Resume_NaoEhKeywordDoLexer()
        {
            Assert.DoesNotContain(VbKeywords.Resume, VbKeywords.TokenKeywords);
            var t = new AspLexer("<% On Error Resume Next %>").Tokenize().Tokens;
            Assert.Contains(t, x => x.Kind == TokenKind.Identifier && VbKeywords.IsResume(x.Text));
            Assert.DoesNotContain(t, x => x.Kind == TokenKind.Keyword && VbKeywords.IsResume(x.Text));
        }

        [Fact]
        public void NextEmOnErrorResumeNext_NaoFechaFor_MesmoComForAberto()
        {
            // Cobre o guard contra o caso que dá errado quando "resume" deixa de
            // ser único: com For aberto, fechar por engano colapsaria até o For.
            AssertRegions(
                "<% For i = 1 To 3\nOn Error Resume Next\nNext %>",
                (BlockKind.For, 1, 3));
        }

        [Fact]
        public void OnErrorResumeNextDentroDeBloco_MantemPais()
        {
            // Function + If com
            // Else contendo On Error Resume Next / Goto 0.
            AssertRegions(
                "<% Function F()\nIf a Then\nx = 1\nElse\nOn Error Resume Next\nOn Error Goto 0\nEnd If\nEnd Function %>",
                (BlockKind.Function, 1, 8), (BlockKind.If, 2, 7));
        }

        [Fact]
        public void IfUmaLinha_NaoAbreBloco()
        {
            AssertRegions("<% If a Then b\nEnd If %>");
            AssertRegions("<% If a Then b Else c\nEnd If %>");
            AssertRegions("<% If a Then b : c\nEnd If %>");
        }

        [Fact]
        public void IfComComentarioAposThen_AbreBloco()
        {
            AssertRegions("<% If a Then ' c\nEnd If %>", (BlockKind.If, 1, 2));
        }

        [Fact]
        public void IfComBloco_AbreEFecha()
        {
            AssertRegions("<% If a Then\nb = 1\nEnd If %>", (BlockKind.If, 1, 3));
        }

        // 6.2 item 2: continuação de linha mantém a linha lógica

        [Fact]
        public void Continuacao_IfUmaLinha()
        {
            AssertRegions("<% If a Then _\nb\nEnd If %>");
        }

        [Fact]
        public void Continuacao_AbreBloco()
        {
            AssertRegions("<% If a Then _\n' c\nEnd If %>", (BlockKind.If, 1, 3));
        }

        // 6.2 item 4: Exit não abre nem fecha

        [Fact]
        public void Exit_NaoAbreNemFecha()
        {
            AssertRegions("<% Sub S\nExit Sub\nEnd Sub %>", (BlockKind.Sub, 1, 3));
        }

        // 6.2 item 5: Else If (duas palavras) aninha; ElseIf não

        [Fact]
        public void ElseIf_MesmoBloco()
        {
            AssertRegions("<% If a Then\nElseIf b Then\nEnd If %>", (BlockKind.If, 1, 3));
        }

        [Fact]
        public void ElseIfSeparado_AbreAninhado()
        {
            AssertRegions("<% If a Then\nElse If b Then\nEnd If\nEnd If %>",
                (BlockKind.If, 1, 4), (BlockKind.If, 2, 3));
        }

        // 6.2 item 6: palavra-chave em string ou comentário é ignorada

        [Fact]
        public void KeywordEmStringOuComentario_Ignorada()
        {
            AssertRegions("<% Sub S\ns = \"Next\"\n' End Sub\nREM End Sub\nEnd Sub %>", (BlockKind.Sub, 1, 5));
        }

        // 6.2 item 7 / R2: blocos atravessam segmentos <% %>

        [Fact]
        public void BlocoAtravessaSegmentos()
        {
            AssertRegions("<% If x Then %>\n<p>html</p>\n<% End If %>", (BlockKind.If, 1, 3));
        }

        // R4: <% vale dentro de comentário HTML

        [Fact]
        public void AspDentroDeComentarioHtml()
        {
            AssertRegions("<!-- <% If x Then %> -->\n<% End If %>", (BlockKind.If, 1, 2));
        }

        // R6: script de servidor e de cliente

        [Fact]
        public void ScriptServer_BlocosReconhecidos()
        {
            AssertRegions("<script runat=\"server\">\nIf x Then\nEnd If\n</script>", (BlockKind.If, 2, 3));
        }

        [Fact]
        public void ScriptClienteJs_BlocosIgnorados()
        {
            AssertRegions("<script>\nIf x Then\nEnd If\n</script>");
        }

        // Identificador após '.' não fecha bloco (rs.End)

        [Fact]
        public void MetodoAposPonto_NaoFechaBloco()
        {
            AssertRegions("<% Sub S\nrs.End\nEnd Sub %>", (BlockKind.Sub, 1, 3));
        }

        // Do While / Loop While / While-Wend

        [Fact]
        public void DoWhile_NaoAbreWhile()
        {
            AssertRegions("<% Do While cond\nLoop %>", (BlockKind.Do, 1, 2));
        }

        [Fact]
        public void LoopWhile_FechaDo()
        {
            AssertRegions("<% Do\nLoop While cond %>", (BlockKind.Do, 1, 2));
        }

        [Fact]
        public void WhileWend()
        {
            AssertRegions("<% While cond\nWend %>", (BlockKind.While, 1, 2));
        }

        [Fact]
        public void WhileLogoDepoisDeLoop_AbreBloco()
        {
            AssertRegions("<% Do\nx = 1\nLoop\nWhile cond\nWend %>",
                (BlockKind.Do, 1, 3), (BlockKind.While, 4, 5));
            AssertRegions("<% Do\nLoop %>\n<% While cond\nWend %>",
                (BlockKind.Do, 1, 2), (BlockKind.While, 3, 4));
        }

        [Fact]
        public void WhileNaLinhaDepoisDeDo_AbreBloco()
        {
            AssertRegions("<% Do\nWhile cond\nWend\nLoop %>",
                (BlockKind.Do, 1, 4), (BlockKind.While, 2, 3));
        }

        [Fact]
        public void LoopWhileComContinuacaoDeLinha_NaoAbreBloco()
        {
            AssertRegions("<% Do\nLoop _\nWhile cond\nWend %>", (BlockKind.Do, 1, 2));
            AssertRegions("<% Do _\nWhile cond\nLoop %>", (BlockKind.Do, 1, 3));
        }

        // Next com variável; For Each

        [Fact]
        public void NextComVariavel_FechaFor()
        {
            AssertRegions("<% For i = 1 To 3\nNext i %>", (BlockKind.For, 1, 2));
        }

        [Fact]
        public void ForEach()
        {
            AssertRegions("<% For Each x In coll\nNext %>", (BlockKind.For, 1, 2));
        }

        // Enum

        [Fact]
        public void Enum_AbreEFecha()
        {
            AssertRegions("<% Enum E\nA = 1\nEnd Enum %>", (BlockKind.Enum, 1, 3));
        }

        // Case-insensitive

        [Fact]
        public void CaseInsensitive()
        {
            AssertRegions("<% IF x THEN\nEND IF %>", (BlockKind.If, 1, 2));
        }

        // R8: recuperação de erro

        [Fact]
        public void FechadorOrfao_Ignorado()
        {
            AssertRegions("<% End If %>");
        }

        [Fact]
        public void FechadorMaisProfundo_DescartaIntermediarios()
        {
            AssertRegions("<% If a Then\nFor i = 1 To 3\nEnd If %>", (BlockKind.If, 1, 3));
        }

        [Fact]
        public void AbridorSemFechador_NaoGeraRegiao()
        {
            AssertRegions("<% If x Then\nb = 1 %>");
        }

        [Fact]
        public void AspNaoFechado_NaoLanca()
        {
            AssertRegions("<% If x Then");
        }

        [Fact]
        public void Vazio_SemRegioes()
        {
            AssertRegions("");
        }
    }
}
