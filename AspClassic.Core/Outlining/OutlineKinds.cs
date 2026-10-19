using AspClassic.Core.Structure;

namespace AspClassic.Core.Outlining
{
    /// <summary>
    /// Classificação usada pelo Collapse to Definitions do editor. "Método"
    /// aqui é o que o usuário quer ver colapsado de uma vez: Sub, Function e
    /// Property. Class/Enum e blocos de controle ficam de fora de propósito —
    /// o comando nativo do VS expande tudo que não é implementação antes de
    /// colapsar as implementações.
    /// </summary>
    public static class OutlineKinds
    {
        public static bool IsMethod(BlockKind kind)
        {
            return kind == BlockKind.Sub
                || kind == BlockKind.Function
                || kind == BlockKind.Property;
        }
    }
}
