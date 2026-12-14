using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using ICSharpCode.AvalonEdit;

internal static class EditorChecks {
    static TextEditor editor;
    static int checks;
    static string scenario;

    // These Win32 calls affect only this verifier's input thread, never the user's foreground app.
    [DllImport("user32.dll")] static extern bool GetKeyboardState(byte[] state);
    [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] state);

    static void Stroke(Key key, ModifierKeys modifiers = ModifierKeys.None) {
        var area = editor.TextArea;
        var original = new byte[256];
        if (!GetKeyboardState(original)) throw new Exception("Cannot inspect the verifier's input thread");
        var local = (byte[])original.Clone();
        foreach (int vk in new[] { 16, 17, 18, 160, 161, 162, 163, 164, 165 }) local[vk] = 0;
        if ((modifiers & ModifierKeys.Control) != 0) local[17] = local[162] = 128;
        if ((modifiers & ModifierKeys.Shift) != 0) local[16] = local[160] = 128;
        try {
            if (!SetKeyboardState(local)) throw new Exception("Cannot simulate an editor shortcut in the verifier");
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(area), Environment.TickCount, key);
            args.RoutedEvent = Keyboard.PreviewKeyDownEvent;
            area.RaiseEvent(args);
            if (!args.Handled) { args.RoutedEvent = Keyboard.KeyDownEvent; area.RaiseEvent(args); }
        } finally { SetKeyboardState(original); }
    }

    static void Start(string name, string marked) {
        scenario = name;
        int pos = marked.IndexOf('|');
        editor.Text = marked.Remove(pos, 1);
        editor.Select(pos, 0);
        editor.Document.UndoStack.ClearAll();
    }
    static void Input(string text) { editor.TextArea.PerformTextInput(text); }
    static void Type(string text) { foreach (char c in text) Input(c.ToString()); }
    static void Check(bool condition, string detail) {
        if (!condition) throw new Exception(scenario + ": " + detail);
        checks++;
    }
    static string Visible(string value) { return value.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t","\\t"); }
    static void Expect(string marked) {
        string actual = editor.Text.Insert(editor.CaretOffset, "|");
        Check(actual == marked, "expected " + Visible(marked) + ", got " + Visible(actual));
    }
    internal static void Bind(FrameworkElement control){editor=(TextEditor)control;}
    internal static void RunShortcut(bool verify) {
        Stroke(Key.Enter, ModifierKeys.Control | (verify ? ModifierKeys.Shift : ModifierKeys.None));
    }

    internal static void Run(FrameworkElement control) {
        editor = (TextEditor)control;
        editor.TextArea.Focus();
        const char template = '\u0060';
        foreach (string pair in new[] { "{}", "[]", "()", "''", "\"\"", new string(template, 2), "｛｝", "（）", "［］" }) {
            Start("pair " + pair, "|");
            char left = pair[0], right = pair[1];
            string half = left >= 0xFF00 ? new string(new[] { (char)(left-0xFEE0), (char)(right-0xFEE0) }) : pair;
            Input(left.ToString()); Expect(half.Insert(1, "|"));
            Input(right.ToString()); Expect(half + "|");
            Start("empty pair backspace " + pair, "|");
            Input(left.ToString()); Stroke(Key.Back); Expect("|");
        }
        Start("nested pairs", "call|"); Type("([{"); Expect("call([{|}])");
        Type("}])"); Expect("call([{}])|");

        Start("block indentation CRLF", "if (ready) {\r\n  if (value) | \r\n}");
        Input("{"); Stroke(Key.Enter);
        Expect("if (ready) {\r\n  if (value) {\r\n    |\r\n  } \r\n}");
        Stroke(Key.Back); Expect("if (ready) {\r\n  if (value) {\r\n  |\r\n  } \r\n}");
        Stroke(Key.Back); Expect("if (ready) {\r\n  if (value) {\r\n|\r\n  } \r\n}");
        Stroke(Key.Back); Expect("if (ready) {\r\n  if (value) {|\r\n  } \r\n}");

        Start("existing LF pair", "let xs = [|]\n");
        Stroke(Key.Enter); Expect("let xs = [\n  |\n]\n");
        Start("unclosed block with trailing comment", "if (x) { // 分支|\n");
        Stroke(Key.Enter); Expect("if (x) { // 分支\n  |\n");
        Start("regular line inherits indent", "  const x = 1;|\n");
        Stroke(Key.Enter); Expect("  const x = 1;\n  |\n");
        Start("brace in comment is prose", "  // 说明 {|\n");
        Stroke(Key.Enter); Expect("  // 说明 {\n  |\n");
        Start("align closer to nested opener", "if (a) {\n  if (b) {\n      |");
        Input("｝"); Expect("if (a) {\n  if (b) {\n  }|");
        Start("mixed leading whitespace", "\t \t|x"); Stroke(Key.Back); Expect("\t|x");
        Start("partial indentation", "   |x"); Stroke(Key.Back); Expect("  |x");
        Start("ordinary backspace", "  word|"); Stroke(Key.Back); Expect("  wor|");
        Start("delete word", "one two|"); Stroke(Key.Back, ModifierKeys.Control); Expect("one |");
        Start("newline before existing closing brace", "if (x) {\n  work();|}");
        Stroke(Key.Enter); Expect("if (x) {\n  work();\n|}");
        Start("empty pair in reopened draft", "array[|]"); Stroke(Key.Back); Expect("array|");
        Start("existing pair in literal is ordinary text", "const s = '(|)';");
        Stroke(Key.Back); Expect("const s = '|)';");
        Start("one undo for a split block", "run(|)\n"); Stroke(Key.Enter);
        Expect("run(\n  |\n)\n"); Stroke(Key.Z, ModifierKeys.Control); Expect("run(|)\n");
        Stroke(Key.Y, ModifierKeys.Control); Check(editor.Text == "run(\n  \n)\n", "redo restores the entire split");

        Start("selection wrapping and undo", "|alpha\nbeta");
        editor.Select(0, editor.Text.Length);
        Input("(");
        Check(editor.Text == "(alpha\nbeta)" && editor.SelectedText == "alpha\nbeta", "selected text stays selected");
        Stroke(Key.Z, ModifierKeys.Control); Check(editor.Text == "alpha\nbeta", "a single undo restores the selection text");
        Stroke(Key.Y, ModifierKeys.Control); Check(editor.Text == "(alpha\nbeta)", "redo restores the wrapped text");
        Start("selection backspace", "a|bcd"); editor.Select(1, 2);
        Stroke(Key.Back); Expect("a|d");
        Start("tab and shift-tab", "|one\ntwo"); editor.Select(0, editor.Text.Length);
        Stroke(Key.Tab); Check(editor.Text == "  one\n  two", "indent both selected lines");
        Stroke(Key.Tab, ModifierKeys.Shift); Check(editor.Text == "one\ntwo", "outdent both selected lines");
        Start("tab at caret", "|"); Stroke(Key.Tab); Expect("  |"); Stroke(Key.Back); Expect("|");

        Start("Chinese string punctuation", "const label = '|';"); Input("｛"); Input("｝");
        Expect("const label = '｛｝|';");
        Start("Chinese comment punctuation", "// |"); Input("｛"); Expect("// ｛|");
        Start("incomplete block comment", "/*\n  |"); Input("("); Expect("/*\n  (|");
        Start("escaped quote", "|"); Input("\""); Input("\\"); Input("\""); Expect("\"\\\"|\"");
        Input("\""); Expect("\"\\\"\"|");
        Start("regular expression literal", "const pattern = /[|]/;"); Input("｛"); Expect("const pattern = /[｛|]/;");
        Start("division followed by code", "const result = total / |;"); Input("("); Expect("const result = total / (|);");
        Start("template interpolation", "|"); Input(template.ToString()); Input("$"); Input("{"); Input("[");
        Expect(template + "\u0024{[|]}" + template);
        Type("]}"); Input("｛"); Expect(template + "\u0024{[]}｛|" + template);
        Start("bulk text input", "|");
        string pasted = "function f() {\n\treturn '｛中文｝';\n}";
        Input(pasted); Expect(pasted + "|");
        Start("replace selection with a paste payload", "|old");
        editor.Select(0, 3); editor.TextArea.Selection.ReplaceSelectionWithText(pasted);
        Expect(pasted + "|");
        Start("pair undo", "|"); Input("{");
        Stroke(Key.Z, ModifierKeys.Control); Expect("|");
        Stroke(Key.Y, ModifierKeys.Control); Check(editor.Text == "{}", "redo restores both braces");
        editor.Select(1, 0); Stroke(Key.Back); Expect("|");
        Stroke(Key.Z, ModifierKeys.Control); editor.Select(1, 0); Input("}"); Expect("{}|");

        Start("typing a runnable exercise", "|");
        Type("function forwardSpan(start, end) "); Input("｛"); Stroke(Key.Enter);
        Type("return end > start ? end - start : 0;");
        Expect("function forwardSpan(start, end) {" + Environment.NewLine + "  return end > start ? end - start : 0;|" + Environment.NewLine + "}");
        Console.WriteLine(checks + " native editor text, caret, selection and shortcut assertions");
    }
}
