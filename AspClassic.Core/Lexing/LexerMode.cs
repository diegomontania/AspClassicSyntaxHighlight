namespace AspClassic.Core.Lexing
{
    public enum LexerMode
    {
        Html,
        HtmlComment,
        Asp,
        ScriptJs,   // <script> de cliente ou runat=server com language=javascript/jscript
        ScriptVb,   // <script runat=server> (padrão) ou language=vbscript (legado IE)
        Style
    }
}
