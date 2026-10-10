using System;
using System.Collections.Generic;

namespace AspClassic.Core.Lexing
{
    /// <summary>
    /// Lexer do ASP clássico. Regra mestra (R4): &lt;% é testado antes de qualquer outra coisa,
    /// em qualquer modo, e salva/restaura o modo externo. Nunca lança exceção por conteúdo
    /// malformado (R8): entrada estranha é pulada caractere a caractere.
    /// </summary>
    public sealed class AspLexer
    {
        private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "if", "then", "else", "elseif", "end", "sub", "function", "class", "property",
            "get", "let", "set", "for", "each", "next", "do", "loop", "while", "until",
            "wend", "select", "case", "with", "exit", "enum", "public", "private", "rem"
        };

        private readonly string _text;
        private int _pos;
        private int _line = 1;
        private LexerMode _mode = LexerMode.Html;
        private LexerMode _outer = LexerMode.Html;
        private bool _inJsBlockComment;
        private bool _inJsTemplateLiteral;
        private readonly List<Token> _tokens = new List<Token>();
        private readonly List<LineState> _lineStates = new List<LineState>();

        public AspLexer(string text)
        {
            _text = text ?? string.Empty; // R8: null vira arquivo vazio
        }

        public LexResult Tokenize()
        {
            _lineStates.Add(CurrentState()); // estado da linha 1
            while (_pos < _text.Length)
            {
                switch (_mode)
                {
                    case LexerMode.Html: ScanHtml(); break;
                    case LexerMode.HtmlComment: ScanHtmlComment(); break;
                    case LexerMode.Asp: ScanVbCode(); break;
                    case LexerMode.ScriptJs: ScanJs(); break;
                    case LexerMode.ScriptVb: ScanVbCode(); break;
                    case LexerMode.Style: ScanStyle(); break;
                }
            }
            _tokens.Add(new Token(TokenKind.EndOfFile, _pos, 0, _line));
            return new LexResult(_tokens, _lineStates);
        }

        private void ScanHtml()
        {
            if (StartsWith("<%"))
            {
                int len = Peek(2) == '=' || Peek(2) == '@' ? 3 : 2;
                Emit(TokenKind.AspOpen, len);
                _outer = LexerMode.Html;
                _mode = LexerMode.Asp;
                return;
            }
            if (StartsWith("<!--"))
            {
                int i = _pos + 4;
                while (i < _text.Length && (_text[i] == ' ' || _text[i] == '\t')) i++;
                if (i + 7 <= _text.Length && _text[i] == '#'
                    && string.Compare(_text, i + 1, "include", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    char next = i + 8 < _text.Length ? _text[i + 8] : '\0';
                    if (next == '\0' || char.IsWhiteSpace(next) || next == '-')
                    {
                        int end = IndexOf("-->", _pos + 4);
                        if (end < 0) end = _text.Length;
                        _tokens.Add(new Token(TokenKind.IncludeDirective, _pos, end - _pos, _line));
                        _pos = end;
                        return;
                    }
                }
                _mode = LexerMode.HtmlComment;
                return;
            }
            if (StartsWithIgnoreCase("<script") && IsTagBoundary(_pos + 7))
            {
                EnterScriptTag();
                return;
            }
            if (StartsWithIgnoreCase("<style") && IsTagBoundary(_pos + 6))
            {
                _mode = LexerMode.Style;
                return;
            }
            char c = _text[_pos];
            if (c == '\r' || c == '\n') { ConsumeNewline(false); return; }
            _pos++;
        }

        private void ScanHtmlComment()
        {
            if (StartsWith("<%"))
            {
                int len = Peek(2) == '=' || Peek(2) == '@' ? 3 : 2;
                Emit(TokenKind.AspOpen, len);
                _outer = LexerMode.HtmlComment;
                _mode = LexerMode.Asp;
                return;
            }
            if (StartsWith("-->")) { Emit(TokenKind.Unknown, 3); _mode = LexerMode.Html; return; }
            char c = _text[_pos];
            if (c == '\r' || c == '\n') { ConsumeNewline(false); return; }
            _pos++;
        }

        private void ScanVbCode()
        {
            bool serverScript = _mode == LexerMode.ScriptVb;
            if (serverScript)
            {
                if (StartsWithIgnoreCase("</script") && IsTagBoundary(_pos + 8))
                {
                    Emit(TokenKind.Unknown, 8);
                    _mode = LexerMode.Html;
                    return;
                }
            }
            else if (StartsWith("%>"))
            {
                Emit(TokenKind.AspClose, 2);
                _mode = _outer;
                return;
            }
            // R4: <% vale em qualquer modo, inclusive dentro de <script> de servidor
            if (StartsWith("<%"))
            {
                int len = Peek(2) == '=' || Peek(2) == '@' ? 3 : 2;
                Emit(TokenKind.AspOpen, len);
                _outer = _mode;
                _mode = LexerMode.Asp;
                return;
            }
            char c = _text[_pos];
            if (c == '\'')
            {
                // comentário até o fim da linha (não consome a quebra)
                int start = _pos;
                while (_pos < _text.Length && _text[_pos] != '\r' && _text[_pos] != '\n') _pos++;
                _tokens.Add(new Token(TokenKind.Comment, start, _pos - start, _line));
                return;
            }
            if (c == '"')
            {
                // string não cruza linha (VBScript)
                int start = _pos;
                _pos++;
                while (_pos < _text.Length && _text[_pos] != '"' && _text[_pos] != '\r' && _text[_pos] != '\n') _pos++;
                if (_pos < _text.Length && _text[_pos] == '"') _pos++;
                _tokens.Add(new Token(TokenKind.String, start, _pos - start, _line));
                return;
            }
            if (c == '\r' || c == '\n') { ConsumeNewline(false); return; }
            if (c == '_')
            {
                // continuação de linha: _ + espaços + quebra de linha
                int p = _pos + 1;
                while (p < _text.Length && (_text[p] == ' ' || _text[p] == '\t')) p++;
                if (p < _text.Length && (_text[p] == '\r' || _text[p] == '\n'))
                {
                    _pos = p;
                    ConsumeNewline(true);
                    return;
                }
                _pos++;
                return;
            }
            if (char.IsLetter(c))
            {
                int start = _pos;
                while (_pos < _text.Length && IsIdentifierPart(_text[_pos])) _pos++;
                string word = _text.Substring(start, _pos - start);
                string lower = word.ToLowerInvariant();
                if (start > 0 && _text[start - 1] == '.')
                {
                    // identificador após '.' nunca é palavra-chave (rs.Close, rs.End)
                    _tokens.Add(new Token(TokenKind.Identifier, start, _pos - start, _line, lower, isDotAdjacent: true));
                    return;
                }
                if (lower == "rem" && !IsIdentifierPart(Peek(0)))
                {
                    // REM isolado inicia comentário
                    while (_pos < _text.Length && _text[_pos] != '\r' && _text[_pos] != '\n') _pos++;
                    _tokens.Add(new Token(TokenKind.Comment, start, _pos - start, _line));
                    return;
                }
                if (Keywords.Contains(word))
                {
                    _tokens.Add(new Token(TokenKind.Keyword, start, _pos - start, _line, lower));
                    return;
                }
                _tokens.Add(new Token(TokenKind.Identifier, start, _pos - start, _line, lower));
                return;
            }
            if (c >= '0' && c <= '9')
            {
                int start = _pos;
                while (_pos < _text.Length && char.IsDigit(_text[_pos])) _pos++;
                if (_pos < _text.Length && _text[_pos] == '.' && char.IsDigit(Peek(1)))
                {
                    _pos++;
                    while (_pos < _text.Length && char.IsDigit(_text[_pos])) _pos++;
                }
                _tokens.Add(new Token(TokenKind.Number, start, _pos - start, _line));
                return;
            }
            _pos++; // pontuação e símbolos: ignorados
        }

        private void ScanJs()
        {
            // R4: <% vale dentro de JS também
            if (StartsWith("<%"))
            {
                int len = Peek(2) == '=' || Peek(2) == '@' ? 3 : 2;
                Emit(TokenKind.AspOpen, len);
                _outer = _mode;
                _mode = LexerMode.Asp;
                return;
            }
            if (_inJsBlockComment)
            {
                if (StartsWith("*/")) { _inJsBlockComment = false; Emit(TokenKind.Unknown, 2); return; }
                char bc = _text[_pos];
                if (bc == '\r' || bc == '\n') { ConsumeNewline(false); return; }
                _pos++;
                return;
            }
            if (StartsWithIgnoreCase("</script") && IsTagBoundary(_pos + 8))
            {
                Emit(TokenKind.Unknown, 8);
                _mode = LexerMode.Html;
                return;
            }
            char c = _text[_pos];
            if (_inJsTemplateLiteral)
            {
                if (c == '\\' && Peek(1) != '\0') { _pos += 2; return; }
                if (c == '`') { _inJsTemplateLiteral = false; _pos++; return; }
                if (c == '\r' || c == '\n') { ConsumeNewline(false); return; }
                _pos++;
                return;
            }
            if (c == '/' && Peek(1) == '*') { _inJsBlockComment = true; _pos += 2; return; }
            if (c == '`') { _inJsTemplateLiteral = true; _pos++; return; }
            if (c == '\'' || c == '"') { SkipJsString(c); return; }
            if (c == '\r' || c == '\n') { ConsumeNewline(false); return; }
            _pos++;
        }

        private void SkipJsString(char quote)
        {
            _pos++;
            while (_pos < _text.Length && _text[_pos] != quote)
            {
                if (_text[_pos] == '\\' && Peek(1) != '\0') _pos++;
                if (_text[_pos] == '\r' || _text[_pos] == '\n') break; // string JS não cruza linha
                _pos++;
            }
            if (_pos < _text.Length && _text[_pos] == quote) _pos++;
        }

        private void ScanStyle()
        {
            if (StartsWith("<%"))
            {
                int len = Peek(2) == '=' || Peek(2) == '@' ? 3 : 2;
                Emit(TokenKind.AspOpen, len);
                _outer = LexerMode.Style;
                _mode = LexerMode.Asp;
                return;
            }
            if (StartsWithIgnoreCase("</style") && IsTagBoundary(_pos + 7))
            {
                Emit(TokenKind.Unknown, 7);
                _mode = LexerMode.Html;
                return;
            }
            char c = _text[_pos];
            if (c == '\r' || c == '\n') { ConsumeNewline(false); return; }
            _pos++;
        }

        private void EnterScriptTag()
        {
            int tagEnd = IndexOfChar('>', _pos);
            if (tagEnd < 0) tagEnd = _text.Length;
            string attrs = _text.Substring(_pos, tagEnd - _pos);
            string lang = GetAttrValue(attrs, "language");
            bool server = HasAttrValue(attrs, "runat", "server");
            _pos = tagEnd < _text.Length ? tagEnd + 1 : tagEnd;
            // Sem language: servidor assume VBScript (padrão do ASP), cliente assume JS.
            if (lang == "javascript" || lang == "jscript") _mode = LexerMode.ScriptJs;
            else if (lang == "vbscript") _mode = LexerMode.ScriptVb;
            else _mode = server ? LexerMode.ScriptVb : LexerMode.ScriptJs;
        }

        private static bool HasAttrValue(string tag, string name, string value)
        {
            string v = GetAttrValue(tag, name);
            return v != null && v == value;
        }

        private static string GetAttrValue(string tag, string name)
        {
            int i = 0;
            while ((i = tag.IndexOf(name, i, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                if (i > 0 && !char.IsWhiteSpace(tag[i - 1])) { i += name.Length; continue; }
                int j = i + name.Length;
                while (j < tag.Length && char.IsWhiteSpace(tag[j])) j++;
                if (j < tag.Length && tag[j] == '=')
                {
                    j++;
                    while (j < tag.Length && char.IsWhiteSpace(tag[j])) j++;
                    int start = j;
                    char quote = '\0';
                    if (j < tag.Length && (tag[j] == '"' || tag[j] == '\'')) { quote = tag[j]; j++; start = j; }
                    while (j < tag.Length)
                    {
                        if (quote != '\0' ? tag[j] == quote : (char.IsWhiteSpace(tag[j]) || tag[j] == '>')) break;
                        j++;
                    }
                    return tag.Substring(start, j - start).ToLowerInvariant();
                }
                i += name.Length;
            }
            return null;
        }

        private void ConsumeNewline(bool isContinuation)
        {
            int len = 1;
            if (_text[_pos] == '\r' && Peek(1) == '\n') len = 2;
            Emit(TokenKind.NewLine, len, isContinuation: isContinuation);
            _line++;
            _lineStates.Add(CurrentState());
        }

        private LineState CurrentState()
        {
            return new LineState(_mode, _outer, _inJsBlockComment, _inJsTemplateLiteral);
        }

        private bool StartsWith(string s)
        {
            return _pos + s.Length <= _text.Length
                && string.CompareOrdinal(_text, _pos, s, 0, s.Length) == 0;
        }

        private bool StartsWithIgnoreCase(string s)
        {
            return _pos + s.Length <= _text.Length
                && string.Compare(_text, _pos, s, 0, s.Length, StringComparison.OrdinalIgnoreCase) == 0;
        }

        private char Peek(int offset)
        {
            return _pos + offset < _text.Length ? _text[_pos + offset] : '\0';
        }

        private bool IsTagBoundary(int index)
        {
            return index >= _text.Length || char.IsWhiteSpace(_text[index]) || _text[index] == '>';
        }

        private static bool IsIdentifierPart(char c)
        {
            return char.IsLetter(c) || char.IsDigit(c) || c == '_';
        }

        private int IndexOf(string sub, int start)
        {
            return _text.IndexOf(sub, start, StringComparison.Ordinal);
        }

        private int IndexOfChar(char c, int start)
        {
            return _text.IndexOf(c, start);
        }

        private void Emit(TokenKind kind, int length, string text = null, bool isContinuation = false)
        {
            _tokens.Add(new Token(kind, _pos, length, _line, text, isContinuation));
            _pos += length;
        }
    }
}
