namespace AspClassic.Core.Lexing
{
    public enum TokenKind
    {
        Unknown,
        AspOpen,          // <%  <%=  <%@
        AspClose,         // %>
        Identifier,
        Keyword,          // palavra-chave VBScript; Text em minúsculas
        Comment,          // ' ou REM até o fim da linha
        String,           // "..." (não cruza linha)
        Number,
        NewLine,          // quebra de linha; IsContinuation = linha anterior terminava com _
        IncludeDirective, // <!--#include ... -->
        EndOfFile
    }
}
