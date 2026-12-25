using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.CSharp;
using TTTIM.MemberSorter;

internal static class Tests
{
    static int checks;
    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        Console.WriteLine("OK " + description);
        checks++;
    }

    static void Order(string test, string input, params string[] pieces)
    {
        var result = MemberSorter.Sort(input);
        int start = 0;
        foreach (var piece in pieces)
        {
            int i = result.IndexOf(piece, start, StringComparison.Ordinal);
            if (i < 0) throw new Exception(test + ": missing " + piece + " in " + result);
            start = i + piece.Length;
        }
        Check(result == MemberSorter.Sort(result), test + " + idempotence");
    }

    static void Skip(string name, string text) => Check(text == MemberSorter.Sort(text), name);

    static void Exact(string name, string input, string expected, SortOptions spacing = default)
    {
        var result = MemberSorter.Sort(input, spacing);
        Check(result == expected && MemberSorter.Sort(result, spacing) == result, name);
    }

    static void AutoRegions()
    {
        Check(SortOptions.TryParse("""{"autoRegions":true,"blankLinesBetweenGroups":1}""",
            out var auto) && auto.AutoRegions, "enable autoRegions");
        Check(!SortOptions.TryParse("""{"autoRegions":"true"}""", out _, out var error)
            && error.Contains("autoRegions"), "invalid autoRegions");
        Check(SortOptions.TryParse("""{"autoRegions":false}""", out var manual) &&
            !manual.AutoRegions, "disable autoRegions");
        const string head = "class C {\n";
        const string field = "    /// docs\n    [A] int f; // field\n";
        const string method = "    // method\n    void M(){}\n";
        const string fields = "    #region Fields\n" + field + "    #endregion\n";
        const string methods = "    #region Methods\n" + method + "    #endregion\n";
        foreach (var eol in new[] { "\n", "\r\n" })
            Exact("auto comments " + eol.Length, (head + method + field + "}").Replace("\n", eol),
                (head + fields + "\n" + methods + "}").Replace("\n", eol), auto);
        Exact("single member", head + field + "}", head + fields + "}", auto);
        Exact("disabled retains regions", head + fields + "}", head + fields + "}", manual);
        Exact("disabled sorts only", head + method + field + "}", head + field + method + "}", manual);
        Exact("no empty regions", "class C {}", "class C {}", auto);
        Exact("compact auto", "class C { void M(){} int f; }",
            head + "    #region Fields\n    int f;\n    #endregion\n\n    #region Methods\n    void M(){}\n    #endregion\n}", auto);
        Exact("preserve empty user region", head + "#region Custom\n#endregion\n}",
            head + "#region Custom\n#endregion\n}", auto);
        Exact("ordinary on does not generate", head + field + "}", head + field + "}");
        Exact("user region normal sort", head + "#region API\n" + method + field + "#endregion\n}",
            head + "#region API\n" + field + "\n" + method + "#endregion\n}", auto);
        const string user = "    #region My API\n    #region Nested\n    void N(){}\n    #endregion\n    #endregion My API\n";
        Exact("manual region in middle", head + field + user + method + "}",
            head + fields + user + methods + "}", auto);
        const string existing = "    #region fields\n    int g;\n    #endregion\n";
        Exact("avoid existing name", head + field + existing + "}", head + field + existing + "}", auto);
        Exact("one name per class", head + field + user + "    int g;\n}",
            head + fields + user + "    int g;\n}", auto);
        const string conflict = "class C {\nstatic int x = F();\npublic static int y = x;\n}";
        Exact("auto initializer guard", conflict,
            head + "#region Fields\nstatic int x = F();\npublic static int y = x;\n#endregion\n}", auto);
        Check(SortOptions.TryParse("""{"autoRegions":true,"categoryOrder":["methods"]}""", out var custom),
            "auto custom order");
        Exact("custom order", head + field + method + "}", head + methods + fields + "}", custom);
        Exact("nested classes auto", "class D {\n" + head + field + "}\n}",
            "class D {\n#region Classes\n" + head + fields + "}\n#endregion\n}", auto);
        Exact("group methods", head + "    void A(){}\n    void B(){}\n}",
            head + "    #region Methods\n    void A(){}\n    void B(){}\n    #endregion\n}", auto);
    }

    static void JsonRules()
    {
        var dir = Path.GetFullPath("fixtures/json");
        string error = null;
        Check(Scope.Enabled(Path.Combine(dir, "sub", "sample.cs"), out var rules, s => error = s)
            && error == null, "JSON config " + error);
        const string head = "class C {\n#region A\n";
        const string tail = "#endregion\n}";
        const string methods = "void A(){}\npublic void B(){}\n";
        const string props = "int X => 0;\nint Y {get;set;}\nint Z {get;}\n";
        Exact("JSON ranks, fallback, spacing and region",
            head + "C(){}\nint f;\nint Z {get;}\npublic void B(){}\nint Y {get;set;}\nvoid A(){}\nint X => 0;\n" + tail,
            head + methods + "\n" + props + "\nint f;\n\nC(){}\n" + tail, rules);
        Check(!Scope.Enabled(Path.Combine(dir, "disabled", "sample.cs"), out _, s => error = s)
            && error == null, "legacy off overrides JSON");
        Check(!Scope.Enabled(Path.Combine(dir, "invalid", "sample.cs"), out _, s => error = s)
            && error.Contains(".tttim-sort") && error.Contains("categoryOrder") && error.Contains("fields"),
            "invalid child reports error and blocks parent");
        Check(!SortOptions.TryParse("""{"enabled":false}""", out _, out error) && error == null, "JSON off");
        Check(SortOptions.TryParse("{}", out var defaults), "empty object defaults");
        Exact("JSON defaults", "class C { void M(){} int f; }", "class C { int f; void M(){} }", defaults);
        Check(SortOptions.TryParse("""{"categoryOrder":["properties"]}""", out var propertyFirst), "partial ranks");
        const string conflict = "class C {\nint x = F();\nint Y {get;} = G();\n}";
        Exact("JSON initializer guard", conflict, conflict, propertyFirst);
        Check(SortOptions.TryParse("""{"accessOrder":["private"],"propertyOrder":["computed"]}""", out var custom),
            "access and property only");
        Exact("JSON DI unaffected", "class C { readonly Guid id; readonly ILogger log; C(ILogger l){log=l;} }",
            "class C { readonly ILogger log; readonly Guid id; C(ILogger l){log=l;} }", custom);
        foreach (var bad in new[] {
            "{", "[]", """{"enabled":"false"}""", """{"unknown":1}""",
            """{"categoryOrder":"fields"}""", """{"accessOrder":["private","private"]}""",
            """{"propertyOrder":["getter"]}""", """{"accessOrder":[0]}""",
            """{"enabled":true,"enabled":false}""", """{"blankLinesWithinGroup":11}""",
            """{"blankLinesBetweenGroups":-1}""", """{"blankLinesWithinGroup":"1"}"""
        })
            Check(!SortOptions.TryParse(bad, out _, out error) && !string.IsNullOrEmpty(error), "invalid " + bad);
    }

    static void BlankLines()
    {
        var path = Path.GetFullPath("fixtures/spacing/sample.cs");
        Check(Scope.Enabled(path, out var rules) && rules.WithinGroup == 0 &&
            rules.BetweenGroups == 2, "spacing config");
        Check(SortOptions.TryParse("on\nblankLinesWithinGroup = 1", out var within) &&
            within.BetweenGroups == null, "within only");
        Check(SortOptions.TryParse("on\r\nblankLinesBetweenGroups=0", out var between) &&
            between.WithinGroup == null, "between only");
        foreach (var bad in new[] { "-1", "11", "1.5", "", "1\nblankLinesWithinGroup=2" })
            Check(!SortOptions.TryParse("on\nblankLinesWithinGroup=" + bad, out _), "reject " + bad);
        Check(!SortOptions.TryParse("on\nunknown=1", out _), "unknown key");
        Check(!SortOptions.TryParse("off\nblankLinesWithinGroup=1", out _), "disabled spacing");

        const string first = "\t/// docs\n\t[A]\n\tpublic int x; // field\n";
        const string second = "\t/* block */\n\tprivate int y;\n";
        const string method = "\t// method\n\t// details\n\tpublic void M(){} // tail\n";
        const string other = "\tprivate void N(){}\n";
        const string head = "class C {\n\n";
        const string tail = "\n}";
        foreach (var eol in new[] { "\n", "\r\n" })
        {
            string Lines(string s) => s.Replace("\n", eol);
            Exact("spacing moves comments " + eol.Length,
                Lines(head + other + "\n" + second + method + "\n\n" + first + tail),
                Lines(head + first + second + "\n\n" + method + other + tail), rules);
            Exact("spacing sorted " + eol.Length,
                Lines(head + first + "  \n\n" + second + method + "\n" + other + tail),
                Lines(head + first + second + "\n\n" + method + other + tail), rules);
        }
        const string input = head + first + second + "\n\n" + method + tail;
        Exact("within independent", input, head + first + "\n" + second + "\n\n" + method + tail, within);
        Exact("between independent", input, head + first + second + method + tail, between);
        Exact("preserve by default", input, input);
        const string prefix = head + first + "\n" + second + "\n#region A\n\n";
        const string suffix = "\n#endregion\n\n" + other + tail;
        Exact("spacing respects region edges", prefix + method + "    int z;\n" + suffix,
            head + first + second + "\n#region A\n\n    int z;\n\n\n" + method + suffix, rules);
        const string compact = "class C { int x; int y; void M(){} }";
        Exact("compact declarations", compact, compact, rules);
        const string inner = "class C {\n\tclass D {\n\t\tint x;\n";
        const string end = "\t\tint y;\n\t}\n}";
        Exact("nested spacing", inner + "\n" + end, inner + end, rules);
        const string block = "\t/* first\n\t   second */\n\tvoid M(){}\n";
        Exact("multiline comment default", head + block + "    int x;\n" + tail,
            head + "    int x;\n" + block + tail);
        const string singleGroup = head + first + "\n" + second + method + tail;
        Exact("between leaves within alone", singleGroup, singleGroup, between);
        const string conflict = "class C {\nstatic int x = F();\n\npublic static int y = x;\n}";
        Exact("initializer guard with spacing", conflict, conflict.Replace("\n\n", "\n"), rules);
    }

    static void ProjectBranches()
    {
        const string head = "class C {\n";
        const string a = "void A(){}\nint a;\n", sa = "int a;\nvoid A(){}\n";
        const string b = "void B(){}\nint b;\n", sb = "int b;\nvoid B(){}\n";
        const string c = "void C1(){}\nint c;\n", sc = "int c;\nvoid C1(){}\n";
        const string end = "#endif // done\n}";
        string Choice(string x, string y, string z) => head + "  #if DEBUG && !SKIP\n" + x +
            "  #elif STAGING || QA\n" + y + "  #else\n" + z + end;
        var debug = new CSharpParseOptions(preprocessorSymbols: new[] { "DEBUG" });
        var release = new CSharpParseOptions();
        var stage = new CSharpParseOptions(preprocessorSymbols: new[] { "DEBUG", "SKIP", "QA" });
        void Verify(string name, string input, string expected, CSharpParseOptions project, SortOptions rules = default)
        {
            string result = MemberSorter.Sort(input, rules, out var reason, project);
            Check(result == expected && MemberSorter.Sort(result, rules, out _, project) == result,
                "branch " + name + (result == expected ? "" : " " + reason + "\n" + result));
        }
        string all = Choice(a,b,c);
        Verify("if", all, Choice(sa,b,c), debug);
        Verify("elif", all, Choice(a,sb,c), stage);
        Verify("else", all, Choice(a,b,sc), release);
        Verify("unknown project", all, all, null);
        Verify("local define", "#define DEBUG\n" + all, "#define DEBUG\n" + Choice(sa,b,c), release);
        Verify("local undef", "#undef DEBUG\n" + all, "#undef DEBUG\n" + Choice(a,b,sc), debug);
        const string nested = "#if DEBUG\n#region Inner\n#if TRACE\n" + c + "#else\n";
        const string tail = "#endif\n#endregion\n#else\n" + b + end;
        Verify("nested", head + a + nested + b + tail, head + sa + nested + sb + tail, debug);
        Verify("class", "#if DEBUG\n" + head + a + "}\n#endif\n", "#if DEBUG\n" + head + sa + "}\n#endif\n", debug);
        Verify("isolated", head + "void M(){}\n#if DEBUG\nint X;\n" + end,
            head + "void M(){}\n#if DEBUG\nint X;\n" + end, debug);
        const string body = "void Run(){\n#if DEBUG\nLog();\n#else\nTick();\n#endif\n}\n";
        Verify("method body", head + a + body + b + "}", head + sa + body + sb + "}", debug);
        const string risky = "static int x=F();\npublic static int z=x;\n";
        Verify("initializers", Choice(risky,b,c), Choice(risky,b,c), debug);
        const string attribute = "#if DEBUG\n[A]\n#endif\n";
        Verify("split attribute", head + attribute + a + "}", head + attribute + a + "}", debug);
        Verify("inactive attribute", head + attribute + a + "}", head + attribute + a + "}", release);
        Verify("CRLF", all.Replace("\n","\r\n"), Choice(a,sb,c).Replace("\n","\r\n"), stage);
        const string malformed = "??? not C#\n";
        Verify("inactive text", Choice(a,b,malformed), Choice(sa,b,malformed), debug);
        Verify("active syntax error", Choice(a,b,malformed), Choice(a,b,malformed), release);
        Check(SortOptions.TryParse("""{"autoRegions":true,"blankLinesBetweenMethods":1}""", out var rules), "branch config");
        Verify("auto regions", Choice(a,b,c), Choice(a,"#region Fields\nint b;\n#endregion\n#region Methods\nvoid B(){}\n#endregion\n",c), stage, rules);
        Check(MemberSorter.SortForProjects(all, default, out var conflict, new[] { debug, release }) == all &&
            conflict.Contains("проект"), "branch linked conflict");
        Check(MemberSorter.SortForProjects(all, default, out _, new[] { debug, debug }) == Choice(sa,b,c),
            "branch linked agreement");
    }

    static void ConditionalAndMethods()
    {
        const string head = "class C {\n";
        const string left = "void M(){}\nint x;\n";
        const string leftSorted = "int x;\nvoid M(){}\n";
        const string right = "void N(){}\nint y;\n";
        const string rightSorted = "int y;\nvoid N(){}\n";
        const string choice = "  #if DEBUG\nvoid D(){}\nint d;\n#if TRACE\nint t;\n#endif\n" +
            "#elif TEST\nint test;\n#else\nvoid R(){}\nint r;\n#endif // keep\n";
        const string body = "void Run(){\n#if DEBUG\nLog();\n#else\nTick();\n#endif\n}\n";
        foreach (var eol in new[] { "\r\n", "\n" })
        {
            string Lines(string s) => s.Replace("\n", eol);
            Exact("conditional nested " + eol.Length, Lines(head + left + choice + right + "}"),
                Lines(head + leftSorted + choice + rightSorted + "}"));
            Exact("conditional method " + eol.Length, Lines(head + left + body + right + "}"),
                Lines(head + leftSorted + body + rightSorted + "}"));
        }
        const string wrapped = "#if true\nclass D {\n" + left + "}\n#endif\n";
        Exact("conditional class", wrapped + head + left + "}", wrapped + head + leftSorted + "}");
        Exact("conditional attribute", head + left + "#if DEBUG\n[A]\n#endif\n" + right + "}",
            head + leftSorted + "#if DEBUG\n[A]\n#endif\n" + right + "}");
        Exact("conditional active modifier", head + left + "#if true\npublic\n#endif\n" + right + "}",
            head + leftSorted + "#if true\npublic\n#endif\n" + right + "}");
        Exact("conditional in region", head + "#region A\n" + left + choice + right + "#endregion\n}",
            head + "#region A\n" + leftSorted + choice + rightSorted + "#endregion\n}");
        const string inactive = "#if NEVER\nvoid Broken(\n#endif\n";
        Exact("conditional disabled fragment", head + left + inactive + "}", head + leftSorted + inactive + "}");
        Skip("conditional no crossing", head + "void M(){}\n" + choice + "int x;\n}");
        Skip("conditional layout attribute", "#if DEBUG\n[StructLayout(LayoutKind.Sequential)]\n#endif\n" + head + left + "}");
        Skip("conditional XML documentation", head + "#if DEBUG\n/// docs\n#endif\n" + left + "}");
        Skip("conditional active XML documentation", head + "#if true\n/// docs\n#endif\n" + left + "}");
        Exact("conditional complete inactive block", head + "#if DEBUG\n" + left + "#endif\n" + right + "}",
            head + "#if DEBUG\n" + left + "#endif\n" + rightSorted + "}");
        const string guarded = head + "static int x=F();\npublic static int z=x;\n";
        Exact("conditional initializer guard", guarded + choice + right + "}", guarded + choice + rightSorted + "}");
        Skip("conditional malformed", head + left + "#if DEBUG\n}");
        Skip("conditional pragma", head + left + "#pragma warning disable\n" + choice + "}");
        Check(SortOptions.TryParse("""{"blankLinesWithinGroup":0,"blankLinesBetweenGroups":2,"blankLinesBetweenMethods":1}""",
            out var options), "methods JSON");
        const string documented = "/// details\n[A]\nprivate void B(){} // tail\n";
        const string method = "public void A(){}\n";
        Exact("methods spacing and comments", head + documented + method + "int a;\n\nint b;\n}",
            head + "int a;\nint b;\n\n\n" + method + "\n" + documented + "}", options);
        Exact("methods no gap through condition", head + method + choice + documented + "}",
            head + method + choice + documented + "}", options);
        Check(SortOptions.TryParse("on\nblankLinesBetweenMethods=0", out var zero), "methods legacy zero");
        Exact("methods zero independent", head + "int x;\n\nint y;\n" + method + "\n" + documented + "}",
            head + "int x;\n\nint y;\n" + method + documented + "}", zero);
        Check(!SortOptions.TryParse("""{"blankLinesBetweenMethods":11}""", out _), "methods limit");
        Check(SortOptions.TryParse("""{"autoRegions":true,"blankLinesBetweenMethods":1}""", out var auto), "methods auto");
        Exact("conditional automatic regions", head + choice + method + documented + "}",
            head + choice + "#region Methods\n" + method + "\n" + documented + "#endregion\n}", auto);
    }

    static void Regions()
    {
        const string pair = "void M(){}\nint x;\n";
        const string sorted = "int x;\nvoid M(){}\n";
        const string head = "class C {\n#region A\n";
        const string tail = "#endregion\n}";
        const string outside = "class C {\nvoid Before(){}\nint a;\n#region A\n";
        const string between = "#endregion\nvoid Between(){}\nint b;\n#region B\n";
        const string after = "#endregion\nvoid After(){}\nint c;\n}";
        Exact("sort before, between and after regions", outside + pair + between + "void N(){}\nint y;\n" + after,
            "class C {\nint a;\nvoid Before(){}\n#region A\n" + sorted +
            "#endregion\nint b;\nvoid Between(){}\n#region B\nint y;\nvoid N(){}\n#endregion\nint c;\nvoid After(){}\n}");
        const string nested = "#region Inner\nvoid N(){}\nint y;\n#endregion\n";
        const string empty = "#region Empty\n// keep\n#endregion\n";
        Exact("nested and empty", head + pair + nested + "void P(){}\nint z;\n" + empty + "int w;\n" + tail,
            head + sorted + "#region Inner\nint y;\nvoid N(){}\n#endregion\nint z;\nvoid P(){}\n" + empty + "int w;\n" + tail);
        const string boundary = "class C {\n    #region A\n    void A(){}\n    #endregion A\n\n    #region B\n";
        const string adjacent = "#endregion A\n// divider\n#region B\n";
        Exact("adjacent regions with initializers",
            head + "void M(){}\nstatic int x = F();\n" + adjacent + "void N(){}\npublic static int y = x;\n" + tail,
            head + "static int x = F();\nvoid M(){}\n" + adjacent + "public static int y = x;\nvoid N(){}\n" + tail);
        const string method = "    // method\n    void M(){} // tail\n";
        const string field = "    /// docs\n    [A] int x;\n";
        foreach (var eol in new[] { "\n", "\r\n" })
            Exact("region trivia " + eol.Length, (boundary + method + "\n" + field + tail).Replace("\n", eol),
                (boundary + field + "\n" + method + tail).Replace("\n", eol));
        const string ctor = "#endregion\n#region Constructor\nC(ILogger l) { log = l; }\n";
        Exact("DI across regions", head + "readonly Guid id;\nreadonly ILogger log;\n" + ctor + tail,
            head + "readonly ILogger log;\nreadonly Guid id;\n" + ctor + tail);
        Exact("nested class region", "class Outer {\n" + head + pair + tail + "\n}",
            "class Outer {\n" + head + sorted + tail + "\n}");
        const string guarded = "#endregion\n#region B\nstatic int a = F();\npublic static int b = a;\n" + tail;
        Exact("initializer conflict isolated to region", head + pair + guarded, head + sorted + guarded);
        Exact("conditional empty region", head + pair + "#if DEBUG\n#endif\n" + tail,
            head + sorted + "#if DEBUG\n#endif\n" + tail);
        Skip("missing endregion", head + pair + "}");
        const string body = "void N(){\n#region B\nint i = 0;\n#endregion\n}\n";
        Exact("region inside method", head + body + pair + tail, head + "int x;\n" + body + "void M(){}\n" + tail);
        Exact("nested class does not block outer region", head + "class D {\n#region D\n" + pair +
            "#endregion\n}\nint n;\n" + tail, head + "int n;\nclass D {\n#region D\n" + sorted + "#endregion\n}\n" + tail);
        Exact("region access stable", head + "private void A(){}\npublic void Z(){}\npublic void B(){}\n" + tail,
            head + "public void Z(){}\npublic void B(){}\nprivate void A(){}\n" + tail);
        Skip("stable methods in region", head + "void Zebra(){}\nvoid Apple(){}\n" + tail);
        const string api = "    #region Public API\n";
        const string endApi = "    #endregion\n";
        const string publicMethods = "    public void Zebra(){}\n    public void Apple(){}\n";
        const string add = "    private void Add() => Count++;\n";
        const string value = "    public int Value => Count;\n";
        const string countField = "    public int Count;\n";
        Exact("one user region with access and categories",
            "class C {\n" + api + add + publicMethods + value + countField + endApi + "}",
            "class C {\n" + api + countField + value + publicMethods + add + endApi + "}");
        Skip("misspelled directive", "class C {\n#refion A\n" + pair + tail);
        Skip("region across method boundary", "class C {\nvoid N(){\n#region A\n}\n" + pair + tail);
        Skip("region splits attribute", "class C {\n[A]\n#region A\n" + pair + tail);
        Skip("region splits docs", "class C {\n/// docs\n#region A\n" + pair + tail);
        Skip("nullable in region", head + pair + "#nullable enable\nint y;\n" + tail);
    }

    static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    static void Settings()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "tttim-" + Guid.NewGuid().ToString("N")));
        var file = Path.Combine(dir.FullName, ".tttim-sort");
        try
        {
            var draft = new SettingsDraft(file);
            draft.Save();
            Check(!draft.Enabled && !File.Exists(file), "no implicit opt-in");
            draft.Enabled = true;
            draft.Save();
            Check(Scope.Enabled(Path.Combine(dir.FullName, "A.cs")), "create JSON");
            const string legacy = "on\r\nblankLinesWithinGroup = 2\r\n";
            File.WriteAllText(file, legacy);
            draft = new SettingsDraft(file);
            draft.Save();
            Check(draft.Within == 2 && File.ReadAllText(file) == legacy, "preserve legacy on OK");
            File.WriteAllText(file, "off");
            draft.AutoRegions = true;
            try { draft.Save(); throw new Exception("external edit overwritten"); }
            catch (IOException) { Check(File.ReadAllText(file) == "off", "protect external edit"); }
            File.WriteAllText(file, """{"enabled":false,"categoryOrder":["methods"],"autoRegions":true}""");
            draft = new SettingsDraft(file);
            Check(!draft.Enabled && draft.AutoRegions && draft.Orders[0][0] == "methods", "disabled retains rules");
            draft.Reset();
            Check(!draft.Enabled && !draft.AutoRegions && draft.Orders[0][0] == "fields", "reset preserves off");

            File.WriteAllText(file, legacy);
            using var view = new SettingsControl { Width = 600, Height = 450 };
            view.Open(file);
            view.CreateControl();
            var controls = Descendants(view).ToArray();
            var preview = controls.OfType<TextBox>().Single(x => x.Multiline);
            var list = controls.OfType<ListBox>().Single();
            var down = controls.OfType<Button>().Single(x => x.Text.Contains("Вниз"));
            var reset = controls.OfType<Button>().Single(x => x.Text.Contains("Сбросить"));
            var group = controls.OfType<ComboBox>().Single(x => x.Items.Count == 3);
            Check(controls.OfType<TextBox>().Single(x => !x.Multiline).Text == file &&
                group.Text == "Категории" && controls.OfType<ComboBox>().Any(x => x.Text == "2"),
                "active path and legacy settings");
            Check(preview.Width > 150 && list.Height > 40 && preview.Text.Contains("class Counter"), "settings layout");
            var methods = controls.OfType<ComboBox>().Single(x => x.AccessibleName == "Между методами");
            methods.SelectedIndex = 2;
            Check(preview.Text.Contains("count = 0; }\r\n\r\n    private void Add"), "methods preview");
            string before = preview.Text;
            down.PerformClick();
            Check(list.Items[0].ToString() == "constructors" && before != preview.Text, "live preview");
            group.SelectedIndex = 1;
            down.PerformClick();
            group.SelectedIndex = 2;
            down.PerformClick();
            controls.OfType<CheckBox>().Single(x => x.Text.Contains("#region")).Checked = true;
            Check(preview.Text.Contains("#region Constructors") && File.ReadAllText(file) == legacy, "draft only");
            view.ApplyChanges();
            draft = new SettingsDraft(file);
            Check(draft.Orders[0][0] == "constructors" && draft.Orders[1][0] == "internal" &&
                draft.Orders[2][0] == "init" && draft.AutoRegions && draft.Within == 2 && draft.Methods == 1, "apply and reload");
            reset.PerformClick();
            Check(!preview.Text.Contains("#region") && new SettingsDraft(file).AutoRegions, "reset pending");
            view.ApplyChanges();
            draft = new SettingsDraft(file);
            Check(draft.Enabled && draft.Within == null && draft.Methods == null && methods.SelectedIndex == 0 && !draft.AutoRegions &&
                draft.Orders[2][0] == "getOnly", "apply reset");
            File.WriteAllText(file, "{");
            view.Open(file);
            view.ApplyChanges();
            Check(!list.Enabled && File.ReadAllText(file) == "{", "invalid config protected");
        }
        finally { File.Delete(file); dir.Delete(); }
    }

    static void Batch()
    {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "tttim-batch-" + Guid.NewGuid().ToString("N")));
        var sub = root.CreateSubdirectory("sub");
        var parent = Path.Combine(root.FullName, ".tttim-sort");
        var config = Path.Combine(sub.FullName, ".tttim-sort");
        var path = Path.Combine(sub.FullName, "Example.cs");
        const string input = "class C {\r\n    void M(){}\r\n    int f;\r\n}";
        var dirty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        BatchFile Inspect(string source, params CSharpParseOptions[] contexts)
        {
            var file = new BatchFile(path);
            if (file.Inspect(dirty, out var options))
                file.Analyze(SourceText.From(source, Encoding.UTF8), options, contexts);
            return file;
        }
        void Reject(BatchFile file, string why)
        {
            bool failed = false;
            try { file.Validate(dirty); }
            catch (InvalidOperationException) { failed = true; }
            Check(failed, "batch rejects " + why);
        }
        try
        {
            File.WriteAllText(path, input, Encoding.UTF8);
            Check(!Inspect(input).Changed, "batch no opt in");
            File.WriteAllText(parent, "on");
            var change = Inspect(input);
            Check(change.Changed && change.Config == parent && change.After.Encoding == Encoding.UTF8 &&
                change.After.ToString() == "class C {\r\n    int f;\r\n    void M(){}\r\n}", "batch preview");
            Check(change.Diff().Contains("-     void M(){}") && change.Diff().Contains("+     void M(){}"), "batch diff");
            change.Validate(dirty);
            dirty.Add(path);
            Check(!Inspect(input).Changed, "batch dirty");
            Reject(change, "new edit");
            dirty.Clear();
            dirty.Add(parent);
            Check(!Inspect(input).Changed, "batch dirty config");
            dirty.Clear();
            Check(!Inspect(input + " ").Changed, "batch stale buffer");
            File.WriteAllText(config, "off");
            Reject(change, "new local rules");
            var excluded = Inspect(input);
            Check(!excluded.Changed && excluded.Reason.Contains("Отключено"), "batch local off");
            File.WriteAllText(config, """{"categoryOrder":["methods"]}""");
            Check(!Inspect(input).Changed, "batch local order");
            File.WriteAllText(config, "{");
            Check(!Inspect(input).Changed, "batch bad JSON");
            File.WriteAllText(config, """{"autoRegions":true}""");
            var regions = Inspect(input);
            Check(regions.After.ToString().Contains("#region Fields"), "batch local regions");
            File.WriteAllText(config, "on");
            Reject(regions, "edited rules");
            const string sample = "class C {\nvoid X(){}\nint a;\n#if DEBUG\nvoid D(){}\nint d;\n#endif\nprivate void Z(){}\npublic void A(){}\n}";
            const string configText = """{"blankLinesBetweenMethods":1}""";
            File.WriteAllText(path, sample);
            File.WriteAllText(config, configText);
            var conditional = Inspect(sample);
            Check(SortOptions.TryParse(configText, out var manual) && conditional.Changed &&
                conditional.After.ToString() == MemberSorter.Sort(sample, manual) &&
                conditional.After.ToString().Contains("public void A(){}\n\nprivate void Z(){}") &&
                conditional.Reason.Contains("#if"), "batch conditional and methods parity");
            var debugProject = new CSharpParseOptions(preprocessorSymbols: new[] { "DEBUG" });
            var releaseProject = new CSharpParseOptions();
            var debugRow = Inspect(sample, debugProject);
            Check(debugRow.Changed && debugRow.After.ToString().Contains("int d;\nvoid D(){}") &&
                debugRow.After.ToString() == MemberSorter.Sort(sample, manual, out _, debugProject), "branch batch project");
            var conflictRow = Inspect(sample, releaseProject, debugProject);
            Check(!conflictRow.Changed && conflictRow.Reason.Contains("проект"), "branch batch solution conflict");
            Check(Inspect(sample, releaseProject).After.ToString().Contains("void D(){}\nint d;"),
                "branch batch inactive");
            File.WriteAllText(path, input, Encoding.UTF8);
            File.WriteAllText(config, "on");
            var row = Inspect(input);
            const string conflict = "class C { static int x = F(); public static int y = x; }";
            File.WriteAllText(path, conflict);
            Reject(row, "external change");
            var guarded = Inspect(conflict);
            Check(!guarded.Changed && guarded.Reason.Contains("инициализатор"), "batch initializer scope");
            File.WriteAllText(path, input, Encoding.UTF8);
            var bytes = File.ReadAllBytes(path);
            int calls = 0;
            foreach (bool commit in new[] { false, true })
            {
                using var dialog = new BatchDialog(new[] { "Project" }, 1) { TopLevel = false };
                int scope = -1;
                dialog.Analyze = (index, progress, token) => {
                    scope = index;
                    return Task.FromResult(new List<BatchFile> { row, excluded });
                };
                dialog.Commit = (selected, token) => {
                    if (selected.Length == 1 && selected[0] == row) calls++;
                    return Task.CompletedTask;
                };
                dialog.Show();
                var controls = Descendants(dialog).ToArray();
                var list = controls.OfType<ListView>().Single();
                Button Button(string name) => controls.OfType<Button>().Single(b => b.Text == name);
                var button = Button("Применить");
                Button("Предпросмотр").PerformClick();
                Check(scope == 1 && list.CheckedItems.Count == 1 && button.Enabled, "batch project preview");
                var tabs = controls.OfType<TabControl>().Single();
                var display = Descendants(dialog).OfType<TextBox>().Single(x => x.Multiline);
                Check(display.Text.Contains("+     void M(){}"), "batch diff visible");
                tabs.SelectedIndex = 1;
                Check(display.Text == input, "batch before visible");
                tabs.SelectedIndex = 2;
                Check(display.Text == row.After.ToString(), "batch after visible");
                Button("Снять выбор").PerformClick();
                Check(!button.Enabled, "batch empty selection");
                Button("Выбрать все").PerformClick();
                Check(list.CheckedItems.Count == 1, "batch skip protected");
                controls.OfType<ComboBox>().Single().SelectedIndex = 0;
                Check(!button.Enabled && list.Items.Count == 0, "batch clear on scope change");
                Button("Предпросмотр").PerformClick();
                Check(scope == 0, "batch solution preview");
                Button(commit ? "Применить" : "Отмена").PerformClick();
                Check(calls == (commit ? 1 : 0) && dialog.AppliedCount == calls && File.ReadAllBytes(path).SequenceEqual(bytes),
                    commit ? "batch selected callback" : "batch cancel leaves bytes intact");
            }
        }
        finally
        {
            File.Delete(path);
            File.Delete(config);
            File.Delete(parent);
            sub.Delete();
            root.Delete();
        }
    }

    [STAThread]
    public static void Main()
    {
        Order("members", @"class C {
    private void M() {}
    public int X { get; set; }
    public event Action E;
    ~C() {}
    public C() {}
    private int x;
    private readonly int y;
    private static int z;
    private const int Max = 1;
    public void A() {}
}", "Max =", "int z", "int y", "int x", "public C()", "~C()", "event", "int X", "void A", "void M");
        Order("properties", @"class C {
    public int Computed => 1;
    public int Mutable { get; set; }
    public int Internal { get; internal set; }
    public int Protected { get; protected set; }
    public int Private { get; private set; }
    public int Init { get; init; }
    public int Read { get; }
}", "Read", "Init", "Private", "Protected", "Internal", "Mutable", "Computed");
        Order("access", "class C { private void A(){} private protected void B(){} protected void C1(){} protected internal void D(){} internal void E(){} public void F(){} }",
            "F()", "E()", "D()", "C1()", "B()", "A()");
        Order("DI", "class C { private readonly Guid id; private readonly ILogger log; public C(ILogger l) { this.log = l ?? throw new Exception(); } }",
            "ILogger log", "Guid id", "public C");
        Order("nested", "class C { class D { void Z(){} int f; } public void X(){} }","X()", "class D","int f","Z()");
        Order("comments", "class C {\r\n    // hello\r\n    void M(){} // tail\r\n\r\n    /// docs\r\n    [A] int f;\r\n}",
            "/// docs\r\n    [A] int f;", "// hello\r\n    void M(){} // tail");
        Order("stable", "class C { void Zebra(){} void Apple(){} int n; }", "int n", "Zebra", "Apple");
        Order("nullable", "#nullable enable\nclass C { void M(){} int n; }", "#nullable enable", "int n", "M()");
        Skip("nullable boundary", "class C { void M(){}\n#nullable disable\nint n; }");
        Order("demo", File.ReadAllText("fixtures/Example.cs"), "int _value;", "int Value", "void Reset", "void Increment");
        Check(!Scope.Enabled(Path.GetFullPath("Tests.cs")), "disabled project");
        Skip("initializer order", "class C { private static int x = F(); public static int y = x; }");
        Skip("mixed initializers", "class C { public int X {get;} = F(); int y = G(); }");
        Order("mapping properties", "class C { void M(){} public int A {get;set;} = F(); " +
            "int field; public int B {get;private set;} = G(); C(){} public int D {get;} }",
            "int field;", "C()", "int D", "int A", "int B", "void M");
        Order("mixed initializer chain", "class C { void M(){} int P {get;} = F(); " +
            "public event Action E = G(); public int x = H(), y = I(); int z; C(){} }",
            "int z;", "C()", "int P", "event Action E", "int x = H(), y = I();", "void M");
        Skip("generated", "// <auto-generated/>\nclass C { void M(){} int x; }");
        Skip("broken", "class C { void M(){} int x }");
        Skip("directives", "class C {\n#region A\nvoid M(){}\n#endregion\nint x;\n}");
        Regions();
        ConditionalAndMethods();
        ProjectBranches();
        BlankLines();
        JsonRules();
        AutoRegions();
        Settings();
        Batch();
        Exact("region order", "class C {\n#region A\nvoid M(){}\nint x;\n#endregion\n}",
            "class C {\n#region A\nint x;\nvoid M(){}\n#endregion\n}");
        Skip("layout", "[StructLayout(LayoutKind.Sequential)] class C { void M(){} int x; }");
        Skip("struct", "struct C { void M(){} int x; }");
        var dir = Path.GetFullPath("fixtures");
        Check(Scope.Enabled(Path.Combine(dir, "sample.cs")), "opt in");
        Check(!Scope.Enabled(Path.Combine(dir, "sample.g.cs")), "generated path");
        Check(!Scope.Enabled(Path.Combine(dir, "obj", "sample.cs")), "obj path");
        Check(!Scope.Enabled(Path.Combine(dir, "bin", "sample.cs")), "bin path");
        Check(!Scope.Enabled(Path.Combine(dir, "excluded", "sample.cs")), "opt out");
        Console.WriteLine(checks + " checks passed");
    }
}
