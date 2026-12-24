#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Elemento.Cinematics
{
    // Turns the evalPixel(u, v, t, beat) code of the HTML into a shader, because Unity cannot run JavaScript.
    // It understands maths code: const / let, numbers, + - * / %, ? :, if / else, for, and the functions of "M"
    // (sin cos tan abs sqrt pow min max atan2 floor ceil exp clamp mix fract smoothstep length hash PI TAU).
    // Anything else gives a clear message, never a wrong picture.
    public static class CodeVisualJsTranslator
    {
        private static readonly Dictionary<string, string> Functions = new Dictionary<string, string>
        {
            { "sin", "sin" }, { "cos", "cos" }, { "tan", "tan" }, { "abs", "abs" }, { "sqrt", "sqrt" }, { "floor", "floor" }, { "ceil", "ceil" }, { "exp", "exp" },
            { "round", "round" }, { "sign", "sign" }, { "log", "log" },
            { "pow", "cv_pow" }, { "min", "cv_min" }, { "max", "cv_max" }, { "atan2", "cv_atan2" }, { "clamp", "cv_clamp" }, { "mix", "cv_mix" },
            { "fract", "cv_fract" }, { "smoothstep", "cv_smoothstep" }, { "length", "cv_length" }, { "hypot", "cv_length" }, { "hash", "cv_hash" }
        };

        private static readonly Regex Token = new Regex(
            @"\s+|//[^\n]*|/\*[\s\S]*?\*/|(?<num>(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?)|(?<id>[A-Za-z_$][\w$]*)|(?<op>===|!==|\*\*|=>|<=|>=|==|!=|&&|\|\||\+\+|--|\+=|-=|\*=|/=|[-+*/%<>=!?:;,.(){}\[\]])|(?<bad>[\s\S])");

        // returns the body of CvCustom, or throws FormatException with a message for the user
        public static string Translate(string js)
        {
            var tokens = new List<string>();
            foreach (Match m in Token.Matches(js ?? ""))
            {
                if (m.Groups["bad"].Success) throw new FormatException("Unity cannot translate the sign '" + m.Value + "'.");
                if (m.Groups["num"].Success || m.Groups["id"].Success || m.Groups["op"].Success) tokens.Add(m.Value);
            }
            if (tokens.Count == 0) throw new FormatException("The JS code is empty.");
            if (!tokens.Contains("return")) throw new FormatException("The JS code has no 'return'.");

            var names = new HashSet<string> { "u", "v", "t", "beat" };
            var o = new StringBuilder("    ");
            bool declaring = false;      // inside "const a = 1, b = 2;"
            int depth = 0, declareDepth = 0;

            for (int i = 0; i < tokens.Count; i++)
            {
                string k = tokens[i];
                string next = i + 1 < tokens.Count ? tokens[i + 1] : "";

                if (k == "const" || k == "let" || k == "var")
                {
                    if (next == "{" || next == "[") throw new FormatException("Unity cannot translate 'const { ... } =' or lists. Write one value per name.");
                    declaring = true;
                    declareDepth = depth;
                    o.Append("float ");
                    names.Add(next);
                    continue;
                }
                if (k == "(") depth++;
                if (k == ")") depth--;
                if (k == ";" ) declaring = false;
                if (k == "," && declaring && depth == declareDepth) names.Add(next);

                if (k == "return")
                {
                    int end = i + 1, level = 0;
                    if (next == "{")
                    {
                        for (; end < tokens.Count; end++)
                        {
                            if ("({[".Contains(tokens[end])) level++;
                            if (")}]".Contains(tokens[end]) && --level == 0) break;
                        }
                        if (end >= tokens.Count) throw new FormatException("A '}' is missing after return {.");
                        ReadResult(tokens.GetRange(i + 2, end - i - 2), names, out string lum, out string tint);
                        o.Append("return float2(" + lum + ", " + tint + ")");
                        i = end;
                        if (i + 1 >= tokens.Count || tokens[i + 1] != ";") o.Append(";\n    ");
                        continue;
                    }
                    for (; end < tokens.Count && tokens[end] != ";" && tokens[end] != "}"; end++) { }
                    string value = Expression(tokens.GetRange(i + 1, end - i - 1), names);
                    if (value == "") throw new FormatException("'return' gives nothing.");
                    o.Append("return (float2)(" + value + ");\n    ");
                    i = end < tokens.Count && tokens[end] == ";" ? end : end - 1;
                    continue;
                }

                o.Append(One(tokens, ref i, names));
                if (k == ";" && depth == 0 || k == "{" || k == "}") o.Append("\n    ");
            }
            return o + "\n    return 0;";
        }

        private static void ReadResult(List<string> tokens, HashSet<string> names, out string lum, out string tint)
        {
            lum = null; tint = null;
            int start = 0, level = 0;
            for (int i = 0; i <= tokens.Count; i++)
            {
                if (i < tokens.Count)
                {
                    if (tokens[i] == "(") level++;
                    if (tokens[i] == ")") level--;
                    if (tokens[i] != "," || level > 0) continue;
                }
                List<string> part = tokens.GetRange(start, i - start);
                start = i + 1;
                if (part.Count == 0) continue;
                // { lum: value } or the short form { lum }
                string value = part.Count == 1 ? Expression(part, names) : part[1] == ":" ? Expression(part.GetRange(2, part.Count - 2), names) : null;
                if (value == null) throw new FormatException("Unity cannot read the result '{ " + string.Join(" ", part) + " }'.");
                if (part[0] == "lum") lum = value;
                else if (part[0] == "tint") tint = value;
                else throw new FormatException("The result can only hold lum and tint, not '" + part[0] + "'.");
            }
            if (lum == null) throw new FormatException("The result has no lum.");
            if (tint == null) tint = lum;
        }

        private static string Expression(List<string> tokens, HashSet<string> names)
        {
            var o = new StringBuilder();
            for (int i = 0; i < tokens.Count; i++) o.Append(One(tokens, ref i, names));
            return o.ToString().Trim();
        }

        private static string One(List<string> tokens, ref int i, HashSet<string> names)
        {
            string k = tokens[i];
            string next = i + 1 < tokens.Count ? tokens[i + 1] : "";

            if ((k == "M" || k == "Math") && next == ".") { i += 2; if (i >= tokens.Count) throw new FormatException("The code ends too early."); k = tokens[i]; next = i + 1 < tokens.Count ? tokens[i + 1] : ""; }

            if (char.IsDigit(k[0]) || (k[0] == '.' && k.Length > 1))
                return k.IndexOf('.') < 0 && k.IndexOf('e') < 0 && k.IndexOf('E') < 0 ? k + ".0" : k.EndsWith(".") ? k + "0" : k;

            if (char.IsLetter(k[0]) || k[0] == '_' || k[0] == '$')
            {
                if (next == "(" && Functions.TryGetValue(k, out string function)) return function;
                switch (k)
                {
                    case "PI": return "3.14159265";
                    case "TAU": return "6.28318531";
                    case "true": return "1.0";
                    case "false": return "0.0";
                    case "if": case "else": case "for": return k + " ";
                    case "p": throw new FormatException("Unity cannot translate 'p' (the shot settings). Write the number instead.");
                }
                if (names.Contains(k)) return "js_" + k.Replace('$', '_');
                throw new FormatException("Unity cannot translate '" + k + "'. Use only maths and the functions of M.");
            }

            switch (k)
            {
                case "===": return " == ";
                case "!==": return " != ";
                case "=>": case "[": case "]": case ".": case "**":
                    throw new FormatException("Unity cannot translate '" + k + "'. Use only simple maths (for a power, write pow(a, b)).");
                case "%": throw new FormatException("Unity cannot translate '%'. Write  a - b * floor(a / b)  instead.");
                case "(": case ")": case ";": case "!": case "++": case "--": return k;
                case ",": return ", ";
                default: return " " + k + " ";
            }
        }

        public static string BuildShader(string shaderName, string js)
        {
            return "// Written by Elemento > Cinematics > Code-Visual Studio from the JS code of one shot. Do not edit: a new bake replaces it.\n" +
                   "Shader \"" + shaderName + "\"\n{\n    SubShader\n    {\n        Cull Off ZWrite Off ZTest Always\n" +
                   Pass("Cells", "CvCellsFrag", Translate(js)) + Pass("Glyphs", "CvGlyphsFrag", null) + "    }\n}\n";
        }

        private static string Pass(string name, string fragment, string body)
        {
            return "        Pass\n        {\n            Name \"" + name + "\"\n            HLSLPROGRAM\n            #pragma target 3.5\n" +
                   "            #pragma vertex CvVert\n            #pragma fragment " + fragment + "\n" +
                   (body == null ? "" : "            #define CODEVISUAL_JS\n") +
                   "            #include \"Assets/ART/Shaders/Cinematics/CodeVisual.hlsl\"\n" +
                   (body == null ? "" : "\nfloat2 CvCustom(float js_u, float js_v, float js_t, float js_beat)\n{\n" + body + "\n}\n\n") +
                   "            ENDHLSL\n        }\n";
        }
    }
}
#endif
