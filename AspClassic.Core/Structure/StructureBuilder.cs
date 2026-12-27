using System.Collections.Generic;
using AspClassic.Core.Lexing;

namespace AspClassic.Core.Structure
{
    /// <summary>
    /// Constrói regiões de colapso a partir dos tokens do lexer.
    /// Regras da seção 6.2 do plano. Nunca lança por conteúdo malformado (R8).
    /// </summary>
    public static class StructureBuilder
    {
        public static IReadOnlyList<Region> Build(IReadOnlyList<Token> tokens)
        {
            var stack = new BlockStack();
            var regions = new List<Region>();
            string prev = null; // palavra-chave anterior (para Exit Sub/Function/For...)

            for (int i = 0; i < tokens.Count; i++)
            {
                var t = tokens[i];
                if (t.Kind != TokenKind.Keyword) continue;
                // 6.2 item 4: Exit Sub/Function/For/Do/Property não abre nem fecha —
                // o token após "exit" é sempre parte do comando Exit.
                if (prev == "exit") { prev = t.Text; continue; }
                switch (t.Text)
                {
                    case "if":
                        if (OpensBlock(tokens, i)) stack.Push(BlockKind.If, t.Start, t.End, t.Line);
                        break;
                    case "sub": stack.Push(BlockKind.Sub, t.Start, t.End, t.Line); break;
                    case "function": stack.Push(BlockKind.Function, t.Start, t.End, t.Line); break;
                    case "class": stack.Push(BlockKind.Class, t.Start, t.End, t.Line); break;
                    case "enum": stack.Push(BlockKind.Enum, t.Start, t.End, t.Line); break;
                    case "property": stack.Push(BlockKind.Property, t.Start, t.End, t.Line); break;
                    case "for": stack.Push(BlockKind.For, t.Start, t.End, t.Line); break;
                    case "do": stack.Push(BlockKind.Do, t.Start, t.End, t.Line); break;
                    case "while":
                        if (!CompletaDoOuLoop(tokens, i)) stack.Push(BlockKind.While, t.Start, t.End, t.Line);
                        break;
                    case "select": stack.Push(BlockKind.SelectCase, t.Start, t.End, t.Line); break;
                    case "with": stack.Push(BlockKind.With, t.Start, t.End, t.Line); break;
                    case "next":
                        // "Next" em "On Error Resume Next" não fecha For
                        // (senão o recovery desempilha até o For e destrói os
                        // blocos pais). "resume" não é palavra que o lexer
                        // tokeniza como Keyword, então olha o token
                        // imediatamente anterior — o fato, não o texto cru,
                        // vem de VbKeywords.
                        if (i == 0 || !VbKeywords.IsResume(tokens[i - 1].Text))
                            Close(stack, regions, BlockKind.For, t.Start, t.End, t.Line);
                        break;
                    case "loop": Close(stack, regions, BlockKind.Do, t.Start, t.End, t.Line); break;
                    case "wend": Close(stack, regions, BlockKind.While, t.Start, t.End, t.Line); break;
                    case "end":
                    {
                        var closeToken = PeekKeyword(tokens, i + 1);
                        if (closeToken != null)
                        {
                            var kind = CloseKindFor(closeToken.Text);
                            if (kind != null)
                            {
                                // "End X": o fechador cobre do "end" ao fim do X.
                                Close(stack, regions, kind.Value, t.Start, closeToken.End, closeToken.Line);
                                i++; // consome o token X de "End X"
                                prev = closeToken.Text;
                                continue;
                            }
                        }
                        break;
                    }
                    // then, else, elseif, case, exit, each, get, let, set, until, public, private: nada
                }
                prev = t.Text;
            }
            // Abridores sem fechador no fim do arquivo: não gerar região (R8).
            return regions;
        }

        private static BlockKind? CloseKindFor(string word)
        {
            switch (word)
            {
                case "if": return BlockKind.If;
                case "sub": return BlockKind.Sub;
                case "function": return BlockKind.Function;
                case "class": return BlockKind.Class;
                case "property": return BlockKind.Property;
                case "enum": return BlockKind.Enum;
                case "select": return BlockKind.SelectCase;
                case "with": return BlockKind.With;
                default: return null;
            }
        }

        private static Token PeekKeyword(IReadOnlyList<Token> tokens, int index)
        {
            if (index < tokens.Count && tokens[index].Kind == TokenKind.Keyword) return tokens[index];
            return null;
        }

        private static void Close(BlockStack stack, List<Region> regions, BlockKind kind, int closerStart, int closerEnd, int closerLine)
        {
            if (stack.Count == 0) return; // fechador órfão: ignorar
            // Fechador que casa com item mais abaixo: desempilha até ele, descartando intermediários (R8).
            while (stack.Count > 0 && stack.TopKind != kind) stack.Pop();
            if (stack.Count == 0) return;
            var open = stack.Pop();
            if (closerEnd > open.Start)
                regions.Add(new Region(kind, open.Start, closerEnd, open.Line, closerLine, open.OpenerEnd, closerStart));
        }

        // "Do While" e "Loop While" são um comando só quando o While vem logo depois,
        // na mesma linha lógica. Em outra linha ou em outro segmento <% %>, ele
        // abre um While ... Wend próprio. Limite: o lexer não emite ":", então
        // "Loop : While x" na mesma linha ainda é lido como "Loop While x".
        private static bool CompletaDoOuLoop(IReadOnlyList<Token> tokens, int whileIndex)
        {
            int j = whileIndex - 1;
            while (j >= 0 && tokens[j].Kind == TokenKind.NewLine && tokens[j].IsContinuation) j--;
            if (j < 0 || tokens[j].Kind != TokenKind.Keyword) return false;
            return tokens[j].Text == "do" || tokens[j].Text == "loop";
        }

        // If de uma linha: há código depois do Then na mesma linha lógica.
        // Comentário não conta como código. Continuação de linha (_) mantém a linha lógica.
        // Tokens estruturais (AspOpen/AspClose/Unknown) são ignorados: permitem Then no fim de um
        // segmento <% ... %> seguido do bloco em HTML (R2).
        private static bool OpensBlock(IReadOnlyList<Token> tokens, int ifIndex)
        {
            int thenIndex = -1;
            for (int j = ifIndex + 1; j < tokens.Count; j++)
            {
                var t = tokens[j];
                if (IsStructural(t)) continue;
                if (t.Kind == TokenKind.NewLine)
                {
                    if (t.IsContinuation) continue;
                    break; // Then não veio na linha lógica
                }
                if (t.Kind == TokenKind.Keyword && t.Text == "then") { thenIndex = j; break; }
            }
            if (thenIndex < 0) return false; // If sem Then: inválido, não abre
            for (int j = thenIndex + 1; j < tokens.Count; j++)
            {
                var t = tokens[j];
                if (IsStructural(t)) continue;
                if (t.Kind == TokenKind.NewLine)
                {
                    if (t.IsContinuation) continue;
                    return true; // nada além de comentário: bloco
                }
                if (t.Kind == TokenKind.Comment) continue;
                return false; // código depois do Then: If de uma linha
            }
            return true;
        }

        private static bool IsStructural(Token t)
        {
            return t.Kind == TokenKind.AspOpen || t.Kind == TokenKind.AspClose
                || t.Kind == TokenKind.Unknown || t.Kind == TokenKind.IncludeDirective
                || t.Kind == TokenKind.EndOfFile;
        }
    }
}
