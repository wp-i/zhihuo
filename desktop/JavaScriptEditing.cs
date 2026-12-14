using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Documents;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;

namespace Zhihuo {
    internal sealed class JavaScriptEditing {
        sealed class Pair {
            internal TextAnchor Start, End;
            internal char Left, Right;
            internal bool IsValid(TextDocument doc) {
                return !Start.IsDeleted && !End.IsDeleted && Start.Offset < End.Offset &&
                    End.Offset < doc.TextLength && doc.GetCharAt(Start.Offset) == Left && doc.GetCharAt(End.Offset) == Right;
            }
        }

        readonly TextEditor editor;
        readonly List<Pair> pairs = new List<Pair>();
        TextDocument Document { get { return editor.Document; } }
        bool CanEdit { get { return !editor.IsReadOnly && !editor.TextArea.OverstrikeMode && !(editor.TextArea.Selection is RectangleSelection); } }

        internal JavaScriptEditing(TextEditor editor) {
            this.editor = editor;
            editor.DocumentChanged += (s, e) => pairs.Clear();
            editor.TextArea.TextEntering += TextEntering;
            CommandManager.AddPreviewExecutedHandler(editor.TextArea, PreviewCommand);
        }

        static bool Blank(char c) { return c == ' ' || c == '\t'; }
        static bool StructuralCloser(char c) { return c == '}' || c == ']' || c == ')'; }
        static char HalfWidth(char c) {
            switch (c) {
                case '｛': case '｝': case '（': case '）': case '［': case '］': return (char)(c - 0xFEE0);
                default: return c;
            }
        }

        bool EscapedAt(int offset) {
            int begin = offset;
            while (begin > 0 && Document.GetCharAt(begin - 1) == '\\') begin--;
            return (offset - begin) % 2 != 0;
        }

        bool CanPairBefore(int offset) {
            if (offset == Document.TextLength) return true;
            char c = Document.GetCharAt(offset);
            return char.IsWhiteSpace(c) || StructuralCloser(c) || ",;:.'\"".IndexOf(c) >= 0 || c == EditingContext.Template;
        }

        Pair PairAt(int offset) {
            pairs.RemoveAll(p => !p.IsValid(Document));
            return pairs.FindLast(p => p.End.Offset == offset);
        }

        bool EmptyPairAt(int offset, EditingContext context) {
            if (offset == 0 || offset == Document.TextLength) return false;
            char left = Document.GetCharAt(offset - 1), right = Document.GetCharAt(offset);
            if (EditingContext.Closer(left) != right) return false;
            if (StructuralCloser(right))
                return context.InCode && context.Innermost != null && context.Innermost.Offset == offset - 1;
            return context.CanSkip(right) && !EscapedAt(offset - 1);
        }

        void Replace(int start, int length, string text, int selectionStart, int selectionLength) {
            using (Document.RunUpdate()) {
                Document.Replace(start, length, text);
                editor.Select(selectionStart, selectionLength);
            }
            editor.TextArea.Caret.BringCaretToView();
        }

        void Surround(int start, int length, char left, char right) {
            string selected = Document.GetText(start, length);
            Replace(start, length, left + selected + right, start + 1, length);
            pairs.RemoveAll(p => !p.IsValid(Document));
            var open = Document.CreateAnchor(start);
            var close = Document.CreateAnchor(start + length + 1);
            open.MovementType = close.MovementType = AnchorMovementType.AfterInsertion;
            pairs.Add(new Pair { Start = open, End = close, Left = left, Right = right });
        }

        void TextEntering(object sender, TextCompositionEventArgs e) {
            if (e.Handled || !CanEdit || e.Text.Length != 1) return;
            char raw = e.Text[0], c = HalfWidth(raw), close = EditingContext.Closer(c);
            if (close == '\0' && !StructuralCloser(c)) return;
            int start = editor.SelectionStart, length = editor.SelectionLength;
            var context = EditingContext.Before(Document, start);
            bool interpolation = c == '{' && context.InTemplate && start > 0 &&
                Document.GetCharAt(start - 1) == '$' && !EscapedAt(start - 1);
            if (raw != c && !context.InCode && !interpolation) return;
            var pair = length == 0 ? PairAt(start) : null;
            bool skip = length == 0 && context.CanSkip(c) && start < Document.TextLength && Document.GetCharAt(start) == c &&
                (pair != null || EmptyPairAt(start, context)) && (StructuralCloser(c) || !EscapedAt(start));
            if (length == 0 && StructuralCloser(c) && context.InCode && AlignCloser(start, c, context.Innermost, skip)) {
                if (skip) pairs.Remove(pair);
            } else if (skip) {
                editor.Select(start + 1, 0);
                editor.TextArea.Caret.BringCaretToView();
                pairs.Remove(pair);
            } else if (close != '\0' && (context.InCode || interpolation) && (length > 0 || CanPairBefore(start))) {
                Surround(start, length, c, close);
            } else if (raw != c) {
                Replace(start, length, c.ToString(), start + 1, 0);
            } else {
                return;
            }
            e.Handled = true;
        }

        bool AlignCloser(int offset, char c, EditingContext.Opening open, bool skip) {
            if (open == null || EditingContext.Closer(open.Value) != c) return false;
            var line = Document.GetLineByOffset(offset);
            var openerLine = Document.GetLineByOffset(open.Offset);
            if (openerLine == line) return false;
            string prefix = Document.GetText(line.Offset, offset - line.Offset);
            if (prefix.Trim(' ', '\t').Length != 0) return false;
            string indent = Document.GetText(TextUtilities.GetLeadingWhitespace(Document, openerLine));
            if (prefix == indent) return false;
            string text = indent + c;
            Replace(line.Offset, prefix.Length + (skip ? 1 : 0), text, line.Offset + text.Length, 0);
            return true;
        }

        void PreviewCommand(object sender, ExecutedRoutedEventArgs e) {
            if (e.Handled || !CanEdit) return;
            if (e.Command == EditingCommands.EnterParagraphBreak || e.Command == EditingCommands.EnterLineBreak) {
                NewLine();
                e.Handled = true;
            } else if (e.Command == EditingCommands.Backspace && Backspace()) {
                e.Handled = true;
            }
        }

        void NewLine() {
            int start = editor.SelectionStart, end = start + editor.SelectionLength;
            var line = Document.GetLineByOffset(start);
            string prefix = Document.GetText(line.Offset, start - line.Offset);
            int leading = 0;
            while (leading < prefix.Length && Blank(prefix[leading])) leading++;
            string indent = prefix.Substring(0, leading);
            var context = EditingContext.Before(Document, start);
            var open = context.Innermost;
            bool deeper = context.CanIndentBlock && open != null && open.Offset == context.LastToken && open.Offset >= line.Offset;

            int next = end;
            if (leading < prefix.Length)
                while (next < Document.TextLength && Blank(Document.GetCharAt(next))) next++;
            string newline = TextUtilities.GetNewLineFromDocument(Document, line.LineNumber);
            bool beforeCloser = context.CanIndentBlock && open != null && next < Document.TextLength &&
                Document.GetCharAt(next) == EditingContext.Closer(open.Value);
            bool split = deeper && beforeCloser;
            if (beforeCloser && !split && leading < prefix.Length)
                indent = Document.GetText(TextUtilities.GetLeadingWhitespace(Document, Document.GetLineByOffset(open.Offset)));
            string inside = newline + indent + (deeper ? editor.Options.IndentationString : "");
            string replacement = split ? inside + newline + indent : inside;
            Replace(start, next - start, replacement, start + inside.Length, 0);
        }

        bool Backspace() {
            if (editor.SelectionLength != 0) return false;
            int offset = editor.CaretOffset;
            if (offset == 0) return false;
            var pair = PairAt(offset);
            bool adjacent = offset < Document.TextLength && EditingContext.Closer(Document.GetCharAt(offset - 1)) == Document.GetCharAt(offset);
            if (adjacent && ((pair != null && pair.Start.Offset == offset - 1) || EmptyPairAt(offset, EditingContext.Before(Document, offset)))) {
                pairs.Remove(pair);
                Replace(offset - 1, 2, "", offset - 1, 0);
                return true;
            }
            var line = Document.GetLineByOffset(offset);
            if (offset == line.Offset) return false;
            int tab = editor.Options.IndentationSize, column = 0, stop = line.Offset;
            for (int i = line.Offset; i < offset; i++) {
                char c = Document.GetCharAt(i);
                if (!Blank(c)) return false;
                if (column % tab == 0) stop = i;
                column += c == '\t' ? tab - column % tab : 1;
            }
            Replace(stop, offset - stop, "", stop, 0);
            return true;
        }
    }
}
