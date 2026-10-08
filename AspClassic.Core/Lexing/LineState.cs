namespace AspClassic.Core.Lexing
{
    // Estado no início de cada linha: alimenta parse incremental no futuro e os testes.
    public struct LineState
    {
        public LineState(LexerMode mode, LexerMode outerMode, bool inJsBlockComment, bool inJsTemplateLiteral)
        {
            Mode = mode;
            OuterMode = outerMode;
            InJsBlockComment = inJsBlockComment;
            InJsTemplateLiteral = inJsTemplateLiteral;
        }

        public LexerMode Mode;
        public LexerMode OuterMode;
        public bool InJsBlockComment;
        public bool InJsTemplateLiteral;
    }
}
