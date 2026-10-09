using System.Linq;
using AspClassic.Core.Coloring;
using AspClassic.Core.Model;
using Xunit;

namespace AspClassic.Core.Tests
{
    // Tarefa 6 do documento: um arquivo de entrada por categoria com a lista
    // esperada de classificações + casos de borda da seção 9.
    public class AspClassificationGoldenTests
    {
        private static void AssertCategories(string src, params (string word, AspTokenCategory category)[] expected)
        {
            var parse = AspParser.Parse(src);
            var tokens = AspTokenClassifier.Classify(parse, src);
            foreach (var (word, category) in expected)
            {
                var start = src.IndexOf(word, System.StringComparison.OrdinalIgnoreCase);
                Assert.True(start >= 0, $"palavra '{word}' não encontrada na entrada");
                var token = tokens.FirstOrDefault(t => t.Start == start);
                Assert.True(token != null, $"palavra '{word}' sem token classificado");
                Assert.True(token.Category == category,
                    $"palavra '{word}': esperado {category}, veio {token.Category}");
            }
        }

        [Fact]
        public void FluxoDeControle()
        {
            AssertCategories(
                "<% If a Then\nElseIf b Then\nElse\nEnd If\nFor i = 1 To 10 Step 2\nNext\nDo While x\nLoop\nSelect Case y\nCase 1\nEnd Select\nWith z\nEnd With %>",
                ("If", AspTokenCategory.ControlFlow), ("Then", AspTokenCategory.ControlFlow),
                ("ElseIf", AspTokenCategory.ControlFlow), ("Else", AspTokenCategory.ControlFlow),
                ("End", AspTokenCategory.ControlFlow), ("For", AspTokenCategory.ControlFlow),
                ("To", AspTokenCategory.ControlFlow), ("Step", AspTokenCategory.ControlFlow),
                ("Next", AspTokenCategory.ControlFlow), ("Do", AspTokenCategory.ControlFlow),
                ("While", AspTokenCategory.ControlFlow), ("Loop", AspTokenCategory.ControlFlow),
                ("Select", AspTokenCategory.ControlFlow), ("Case", AspTokenCategory.ControlFlow),
                ("With", AspTokenCategory.ControlFlow));
        }

        [Fact]
        public void DeclaracoesEModificadores()
        {
            AssertCategories(
                "<% Private Function F(ByVal a, ByRef b)\nDim x\nReDim Preserve arr(1)\nSet o = New C\nConst K = 1 %>",
                ("Private", AspTokenCategory.Modifier), ("Function", AspTokenCategory.VbKeyword),
                ("ByVal", AspTokenCategory.Modifier), ("ByRef", AspTokenCategory.Modifier),
                ("Dim", AspTokenCategory.VbKeyword), ("ReDim", AspTokenCategory.VbKeyword),
                ("Preserve", AspTokenCategory.VbKeyword), ("Set", AspTokenCategory.VbKeyword),
                ("New", AspTokenCategory.VbKeyword), ("Const", AspTokenCategory.VbKeyword));
        }

        [Fact]
        public void ConstantesDeLinguagemEOperadoresPalavra()
        {
            AssertCategories(
                "<% x = Empty And Null Or True Mod 2 Is Nothing %>",
                ("Empty", AspTokenCategory.ConstantLanguage), ("And", AspTokenCategory.VbKeyword),
                ("Null", AspTokenCategory.ConstantLanguage), ("Or", AspTokenCategory.VbKeyword),
                ("True", AspTokenCategory.ConstantLanguage), ("Mod", AspTokenCategory.VbKeyword),
                ("Is", AspTokenCategory.VbKeyword), ("Nothing", AspTokenCategory.ConstantLanguage));
        }

        [Fact]
        public void StringsComentariosNumeros()
        {
            AssertCategories(
                "<% s = \"abc\" ' coment\nrem coment2\nn = 42 %>",
                ("\"abc\"", AspTokenCategory.VbString),
                ("' coment", AspTokenCategory.VbComment),
                ("rem coment2", AspTokenCategory.VbComment),
                ("42", AspTokenCategory.VbNumber));
        }

        [Fact]
        public void NomeDeFuncao_DefinicaoEChamada()
        {
            AssertCategories(
                "<% Function MinhaFunca(a)\nMinhaFunca = a\nEnd Function\nx = MinhaFunca(1) %>",
                ("MinhaFunca", AspTokenCategory.FunctionName),
                ("End", AspTokenCategory.ControlFlow));
        }

        [Fact]
        public void ObjetosColecoesMembros_ContextFree()
        {
            AssertCategories(
                "<% Request Server Session\nForm Cookies ServerVariables\nBuffer Timeout Write Lock %>",
                ("Request", AspTokenCategory.AspObject), ("Server", AspTokenCategory.AspObject),
                ("Session", AspTokenCategory.AspObject),
                ("Form", AspTokenCategory.IntrinsicCollection),
                ("Cookies", AspTokenCategory.IntrinsicCollection),
                ("ServerVariables", AspTokenCategory.IntrinsicCollection),
                ("Buffer", AspTokenCategory.IntrinsicMember),
                ("Timeout", AspTokenCategory.IntrinsicMember),
                ("Write", AspTokenCategory.IntrinsicActionMember),
                ("Lock", AspTokenCategory.IntrinsicActionMember));
        }

        [Fact]
        public void FuncoesInternasEConstantesVb()
        {
            AssertCategories(
                "<% s = CStr(vbCrLf) & UBound(a)\nx = vbTextCompare %>",
                ("CStr", AspTokenCategory.BuiltinFunction),
                ("vbCrLf", AspTokenCategory.BuiltinConstant),
                ("UBound", AspTokenCategory.BuiltinFunction),
                ("vbTextCompare", AspTokenCategory.BuiltinConstant)); // §9.1 corrigido
        }

        [Fact]
        public void VariavelComum_EhVariable()
        {
            AssertCategories("<% x = sResultado + total %>",
                ("sResultado", AspTokenCategory.Variable),
                ("total", AspTokenCategory.Variable));
        }

        [Fact]
        public void BordaSecao9_ReturnContinue_DictionaryArtefatos_SaoVariaveis()
        {
            // §9.3: Return/Continue não são VBScript; §9.8: artefatos de
            // Dictionary removidos — soltos viram variável comum (com "("
            // viram chamada de função do usuário, como qualquer identificador).
            AssertCategories("<% Return\nContinue\nx = Add : y = Item %>",
                ("Return", AspTokenCategory.Variable),
                ("Continue", AspTokenCategory.Variable),
                ("Add", AspTokenCategory.Variable),
                ("Item", AspTokenCategory.Variable));
        }

        [Fact]
        public void BordaSecao9_BinaryRead()
        {
            // §9.2: BinaryRead (não "BianryRead") é membro do Request.
            AssertCategories("<% Request.BinaryRead n %>",
                ("BinaryRead", AspTokenCategory.IntrinsicMember));
        }
    }
}
