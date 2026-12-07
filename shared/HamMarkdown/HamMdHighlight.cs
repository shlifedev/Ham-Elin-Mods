using System;
using System.Collections.Generic;
using System.Text;

namespace HamShared {
    // Syntax colors for code blocks in the colors of GitHub's light theme: comments, strings,
    // numbers and constants, keywords and the names of called functions. A small scanner shared
    // by the C family, Python, shell, JSON, YAML, Lua, SQL and diff; another language is plain.
    internal static class HamMdHighlight {
        const string Comment = "#59636e", Str = "#0a3069", Constant = "#0550ae", Keyword = "#cf222e", Function = "#6639ba",
            Added = "#116329", Removed = "#82071e", AddedBack = "#dafbe1", RemovedBack = "#ffebe9", Heading = "#0550ae";

        sealed class Language {
            internal string Line, BlockStart, BlockEnd;
            internal bool Backtick, KeysAsConstants;
            internal HashSet<string> Words;
        }

        static readonly string[] CWords = {
            "abstract", "as", "async", "await", "base", "bool", "break", "byte", "case", "catch", "char", "class", "const", "continue",
            "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally", "float",
            "for", "foreach", "fn", "func", "function", "get", "go", "if", "implicit", "impl", "import", "in", "int", "interface",
            "internal", "is", "let", "lock", "long", "match", "mod", "mut", "namespace", "new", "null", "nil", "object", "operator",
            "out", "override", "package", "params", "private", "protected", "pub", "public", "readonly", "ref", "return", "sbyte",
            "sealed", "set", "short", "sizeof", "static", "string", "struct", "super", "switch", "this", "throw", "true", "try",
            "type", "typeof", "uint", "ulong", "undefined", "unsafe", "use", "ushort", "using", "var", "virtual", "void", "volatile",
            "where", "while", "yield", "export", "extends", "from", "implements", "instanceof", "of", "with",
        };
        static readonly string[] PyWords = {
            "and", "as", "assert", "async", "await", "break", "class", "continue", "def", "del", "elif", "else", "except", "False",
            "finally", "for", "from", "global", "if", "import", "in", "is", "lambda", "None", "nonlocal", "not", "or", "pass",
            "raise", "return", "True", "try", "while", "with", "yield", "self",
        };
        static readonly string[] ShWords = {
            "if", "then", "else", "elif", "fi", "for", "in", "do", "done", "while", "until", "case", "esac", "function", "return",
            "export", "local", "echo", "cd", "exit", "true", "false", "param", "foreach", "switch",
        };
        static readonly string[] LuaWords = {
            "and", "break", "do", "else", "elseif", "end", "false", "for", "function", "if", "in", "local", "nil", "not", "or",
            "repeat", "return", "then", "true", "until", "while",
        };
        static readonly string[] SqlWords = {
            "select", "from", "where", "insert", "into", "values", "update", "set", "delete", "create", "table", "drop", "alter",
            "join", "left", "right", "inner", "outer", "on", "group", "by", "order", "having", "limit", "and", "or", "not", "null",
            "as", "distinct", "union", "all", "case", "when", "then", "else", "end", "is", "in", "like", "primary", "key",
        };

        static Language For(string lang) {
            switch ((lang ?? "").Trim().ToLowerInvariant()) {
                case "c": case "cpp": case "c++": case "h": case "cs": case "csharp": case "c#": case "java": case "js":
                case "javascript": case "jsx": case "ts": case "typescript": case "tsx": case "go": case "rust": case "rs":
                case "kotlin": case "kt": case "swift": case "dart": case "scala": case "php": case "hlsl": case "glsl": case "shader":
                    return new Language { Line = "//", BlockStart = "/*", BlockEnd = "*/", Backtick = true, Words = Set(CWords, false) };
                case "json": case "jsonc": case "json5":
                    return new Language { Line = "//", BlockStart = "/*", BlockEnd = "*/", KeysAsConstants = true, Words = Set(new[] { "true", "false", "null" }, false) };
                case "py": case "python":
                    return new Language { Line = "#", Words = Set(PyWords, false) };
                case "sh": case "bash": case "shell": case "zsh": case "ps1": case "powershell": case "pwsh":
                    return new Language { Line = "#", Words = Set(ShWords, true) };
                case "yaml": case "yml": case "toml": case "ini":
                    return new Language { Line = "#", KeysAsConstants = true, Words = Set(new[] { "true", "false", "null", "yes", "no" }, true) };
                case "lua":
                    return new Language { Line = "--", Words = Set(LuaWords, false) };
                case "sql":
                    return new Language { Line = "--", BlockStart = "/*", BlockEnd = "*/", Words = Set(SqlWords, true) };
                case "css": case "scss":
                    return new Language { BlockStart = "/*", BlockEnd = "*/", Words = Set(new string[0], false) };
                case "xml": case "html": case "md": case "markdown":
                    return new Language { BlockStart = "<!--", BlockEnd = "-->", Words = Set(new string[0], false) };
                default:
                    return null;
            }
        }

        static HashSet<string> Set(string[] words, bool ignoreCase) {
            return new HashSet<string>(words, ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        }

        // The code as TextMeshPro rich text. Every "<" of the code is shown as itself.
        internal static string Render(string code, string lang) {
            string name = (lang ?? "").Trim().ToLowerInvariant();
            if (name == "diff" || name == "patch") return Diff(code);
            var language = For(name);
            if (language == null) return HamMdInline.Literal(code);
            var result = new StringBuilder(code.Length * 2);
            int i = 0;
            while (i < code.Length) {
                char c = code[i];
                if (language.BlockStart != null && At(code, i, language.BlockStart)) {
                    int end = code.IndexOf(language.BlockEnd, i + language.BlockStart.Length, StringComparison.Ordinal);
                    end = end < 0 ? code.Length : end + language.BlockEnd.Length;
                    Color(result, code.Substring(i, end - i), Comment);
                    i = end;
                    continue;
                }
                if (language.Line != null && At(code, i, language.Line) && !(language.Line == "#" && i > 0 && code[i - 1] == '$')) {
                    int end = code.IndexOf('\n', i);
                    if (end < 0) end = code.Length;
                    Color(result, code.Substring(i, end - i), Comment);
                    i = end;
                    continue;
                }
                if (c == '"' || c == '\'' || (c == '`' && language.Backtick)) {
                    int end = i + 1;
                    while (end < code.Length && code[end] != c && code[end] != '\n') end += code[end] == '\\' ? 2 : 1;
                    end = Math.Min(code.Length, end + 1);
                    string token = code.Substring(i, end - i);
                    bool key = language.KeysAsConstants && NextNonSpace(code, end) == ':';
                    Color(result, token, key ? Constant : Str);
                    i = end;
                    continue;
                }
                if (char.IsDigit(c) && (i == 0 || !IsWord(code[i - 1]))) {
                    int end = i + 1;
                    while (end < code.Length && (char.IsLetterOrDigit(code[end]) || code[end] == '.' || code[end] == '_')) end++;
                    Color(result, code.Substring(i, end - i), Constant);
                    i = end;
                    continue;
                }
                if (IsWordStart(c)) {
                    int end = i + 1;
                    while (end < code.Length && IsWord(code[end])) end++;
                    string word = code.Substring(i, end - i);
                    if (language.Words.Contains(word)) Color(result, word, Keyword);
                    else if (language.KeysAsConstants && NextNonSpace(code, end) == ':' && LineStartBefore(code, i)) Color(result, word, Constant);
                    else if (NextNonSpace(code, end) == '(') Color(result, word, Function);
                    else result.Append(word);
                    i = end;
                    continue;
                }
                result.Append(c == '<' ? "<noparse><</noparse>" : c.ToString());
                i++;
            }
            return result.ToString();
        }

        // Added lines green, removed lines red, each on its own background, as GitHub shows a diff.
        static string Diff(string code) {
            var result = new StringBuilder();
            string[] lines = code.Split('\n');
            for (int k = 0; k < lines.Length; k++) {
                string line = lines[k];
                string text = HamMdInline.Literal(line);
                if (line.StartsWith("+") && !line.StartsWith("+++")) result.Append("<mark=").Append(AddedBack).Append("><color=").Append(Added).Append('>').Append(text).Append("</color></mark>");
                else if (line.StartsWith("-") && !line.StartsWith("---")) result.Append("<mark=").Append(RemovedBack).Append("><color=").Append(Removed).Append('>').Append(text).Append("</color></mark>");
                else if (line.StartsWith("@@")) result.Append("<color=").Append(Heading).Append('>').Append(text).Append("</color>");
                else result.Append(text);
                if (k < lines.Length - 1) result.Append('\n');
            }
            return result.ToString();
        }

        static void Color(StringBuilder result, string token, string color) {
            result.Append("<color=").Append(color).Append('>').Append(HamMdInline.Literal(token)).Append("</color>");
        }

        static bool At(string s, int i, string token) { return string.CompareOrdinal(s, i, token, 0, token.Length) == 0; }
        static bool IsWordStart(char c) { return char.IsLetter(c) || c == '_' || c == '$' || c == '@'; }
        static bool IsWord(char c) { return char.IsLetterOrDigit(c) || c == '_' || c == '$'; }

        static char NextNonSpace(string s, int i) {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t')) i++;
            return i < s.Length ? s[i] : '\0';
        }

        // True when only spaces or a list dash stand between the start of the line and i, as for a YAML key.
        static bool LineStartBefore(string s, int i) {
            for (int k = i - 1; k >= 0 && s[k] != '\n'; k--)
                if (s[k] != ' ' && s[k] != '\t' && s[k] != '-') return false;
            return true;
        }
    }
}
