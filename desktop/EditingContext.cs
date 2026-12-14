using System;
using System.Collections.Generic;
using ICSharpCode.AvalonEdit.Document;

namespace Zhihuo {
    // The editor must also handle incomplete expressions, before they can be parsed or run.
    internal sealed class EditingContext {
        internal sealed class Opening {
            internal char Value;
            internal int Offset;
            internal bool TemplateHole;
        }

        internal const char Template = '\u0060';
        const char LineComment = 'L', BlockComment = 'B', RegExp = '/';
        readonly Stack<Opening> openings = new Stack<Opening>();
        char mode;
        internal int LastToken = -1;
        internal bool InCode { get { return mode == '\0'; } }
        internal bool InTemplate { get { return mode == Template; } }
        internal bool CanIndentBlock { get { return InCode || mode == LineComment; } }
        internal Opening Innermost { get { return openings.Count == 0 ? null : openings.Peek(); } }

        internal static char Closer(char c) {
            switch (c) {
                case '(': return ')';
                case '[': return ']';
                case '{': return '}';
                case '\'': case '"': case Template: return c;
                default: return '\0';
            }
        }

        internal bool CanSkip(char c) {
            return c == '\'' || c == '"' || c == Template ? mode == c : InCode;
        }

        static bool WordChar(char c) {
            return char.IsLetterOrDigit(c) || c == '_' || c == '$';
        }

        static bool ExpectsExpression(string word) {
            switch (word) {
                case "return": case "throw": case "case": case "delete": case "void": case "typeof":
                case "instanceof": case "in": case "of": case "new": case "yield": case "await":
                case "else": case "do": return true;
                default: return false;
            }
        }

        internal static EditingContext Before(TextDocument document, int offset) {
            var state = new EditingContext();
            string text = document.GetText(0, offset);
            bool expression = true, inCharClass = false;
            for (int i = 0; i < text.Length; i++) {
                char c = text[i], next = i + 1 < text.Length ? text[i + 1] : '\0';
                if (state.mode == LineComment) {
                    if (c == '\r' || c == '\n') state.mode = '\0';
                    continue;
                }
                if (state.mode == BlockComment) {
                    if (c == '*' && next == '/') { state.mode = '\0'; i++; }
                    continue;
                }
                if (!state.InCode) {
                    if (c == '\\') { i++; continue; }
                    if (state.InTemplate && c == '$' && next == '{') {
                        state.LastToken = ++i;
                        state.openings.Push(new Opening { Value = '{', Offset = i, TemplateHole = true });
                        state.mode = '\0';
                        expression = true;
                    } else if (state.mode == RegExp && c == '[') {
                        inCharClass = true;
                    } else if (state.mode == RegExp && c == ']') {
                        inCharClass = false;
                    } else if ((c == state.mode && !inCharClass) || (!state.InTemplate && (c == '\n' || c == '\r'))) {
                        state.mode = '\0';
                        inCharClass = false;
                        expression = false;
                    }
                    continue;
                }
                if (char.IsWhiteSpace(c)) continue;
                if (c == '/' && (next == '/' || next == '*')) {
                    state.mode = next == '/' ? LineComment : BlockComment;
                    i++;
                    continue;
                }
                state.LastToken = i;
                if (WordChar(c)) {
                    int begin = i;
                    while (i + 1 < text.Length && WordChar(text[i + 1])) i++;
                    expression = ExpectsExpression(text.Substring(begin, i - begin + 1));
                } else if (c == '\'' || c == '"' || c == Template || (c == '/' && expression)) {
                    state.mode = c;
                } else if (c == '{' || c == '(' || c == '[') {
                    state.openings.Push(new Opening { Value = c, Offset = i });
                    expression = true;
                } else if (c == '}' || c == ')' || c == ']') {
                    var open = state.Innermost;
                    if (open != null && Closer(open.Value) == c) {
                        state.openings.Pop();
                        if (open.TemplateHole) state.mode = Template;
                    }
                    expression = false;
                } else if ((c == '+' || c == '-') && next == c) {
                    i++; // A postfix increment or decrement can be followed by division.
                } else {
                    expression = c != '.';
                }
            }
            return state;
        }
    }
}
