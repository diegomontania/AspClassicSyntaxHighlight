using System.Collections.Generic;

namespace AspClassic.Core.Definitions
{
    /// <summary>Entrada de IntelliSense: função, sub, propriedade ou statement.</summary>
    public sealed class AspDefinitionEntry
    {
        public string Name { get; set; }
        public string Kind { get; set; }        // function | sub | property get | property let | property set
        public string Signature { get; set; }   // linha de definição original
        public string Summary { get; set; }
        public List<AspParameter> Parameters { get; set; } = new List<AspParameter>();
        public string ClassName { get; set; }   // nulo para globais
    }

    public sealed class AspParameter
    {
        public string Name { get; set; }
        public string Doc { get; set; }
    }
}
