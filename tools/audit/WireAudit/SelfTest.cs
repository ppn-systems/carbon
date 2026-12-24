// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace WireAudit;

/// <summary>
/// <c>--self-test</c>: the rules that need no workspace, run on small sources held here. Each check names the
/// report row it expects, so a rule that stops working is seen before the report misleads somebody.
/// </summary>
internal static class SelfTest
{
    private const string Contracts = """
        namespace Audit.Contracts.C2S;
        public sealed class SerializePackableAttribute : System.Attribute { }
        public sealed class SerializeOrderAttribute(int order) : System.Attribute { public int Order => order; }
        public static class TestOpCode
        {
            public const ushort First = 1;
            public const ushort Second = 2;
        }
        [SerializePackable] public sealed class First
        {
            public static ushort StaticOpCode => (ushort)1;
            [SerializeOrder(0)] public string Name { get; set; }
            [SerializeOrder(1)] public int Outer { get; set; }
            [SerializeOrder(2)] public int Inner { get; set; }
        }
        [SerializePackable] public sealed class Second
        {
            public static ushort StaticOpCode => (ushort)2;
            [SerializeOrder(0)] public int Value { get; set; }
        }
        """;

    // Two members that call each other, in shared code; only Ping is also called from a side.
    private const string Shared = """
        using Audit.Contracts.C2S;
        public static class Mapper
        {
            public static void Ping(First p) { p.Outer = 1; Pong(p); }
            public static void Pong(First p) { p.Inner = 1; Ping(p); }
        }
        """;

    // The same shape on one side, each half sending a packet; only Left is called from an entry point.
    private const string Server = """
        using Audit.Contracts.C2S;
        public static class Loop
        {
            public static void Left() { _ = new First(); Right(); }
            public static void Right() { _ = new Second(); Left(); }
        }
        public static class Host
        {
            public static void Main() { Loop.Left(); Mapper.Ping(null); }
            public static string Look(First p) => p.Name!;
        }
        """;

    private static readonly (string Expression, bool Read, bool Write)[] s_expressions =
    [
        ("_ = p.Field;", true, false),
        ("_ = p.Field!;", true, false),
        ("_ = p.Field!.Length;", true, false),
        ("_ = p?.Field!;", true, false),
        ("p.Field = 1;", false, true),
        ("p.Field += 1;", true, true),
        ("p.Field++;", true, true),
        ("p.Field--;", true, true),
        ("++p.Field;", true, true),
        ("--p.Field;", true, true),
        ("_ = -p.Field;", true, false),
        ("_ = !p.Field;", true, false),
        ("p.Field.Add(1);", false, true),
        ("p.Field!.Add(1);", false, true),
        ("p.Field![0] = 1;", false, true),
        ("F(out p.Field);", false, true),
        ("F(ref p.Field);", true, true),
    ];

    public static int Run()
    {
        List<string> failures = [];
        CheckExpressions(failures);
        CheckGraph(failures);
        foreach (string failure in failures)
        {
            Console.Error.WriteLine("self-test: " + failure);
        }

        Console.Error.WriteLine(failures.Count == 0 ? "self-test: OK" : $"self-test: {failures.Count} failure(s)");
        return failures.Count == 0 ? 0 : 1;
    }

    private static void CheckExpressions(List<string> failures)
    {
        foreach ((string expression, bool read, bool write) in s_expressions)
        {
            SimpleNameSyntax name = CSharpSyntaxTree.ParseText("class C { void M() { " + expression + " } }")
                .GetRoot().DescendantNodes().OfType<SimpleNameSyntax>()
                .First(static n => n.Identifier.ValueText == "Field");
            (bool Read, bool Write) got = Program.Analyzer.Classify(name);
            if (got != (read, write))
            {
                failures.Add($"`{expression}` is read={got.Read} write={got.Write}, expected read={read} write={write}");
            }
        }
    }

    private static void CheckGraph(List<string> failures)
    {
        (string Path, string Source)[] sources =
        [
            ("contracts/Packets.cs", Contracts),
            ("engine/Mapper.cs", Shared),
            ("server/Host.cs", Server),
        ];

        string report = Report(sources);
        string[] expected =
        [
            "| 0 | `Name` | `string` | — | server |",
            "| 1 | `Outer` | `int` | server | — |",
            "| 2 | `Inner` | `int` | server | — |",
            "| `First` | C2S | server | — | 3 |",
            "| `Second` | C2S | server | — | 1 |",
        ];
        failures.AddRange(expected.Where(row => !report.Contains(row, StringComparison.Ordinal)).Select(static row => "no row " + row));

        if (Report([.. sources.Reverse()]) != report)
        {
            failures.Add("the report depends on the order of the files");
        }
    }

    private static string Report((string Path, string Source)[] sources)
    {
        Program.Analyzer analyzer = new(null, sources);
        analyzer.Run();
        return analyzer.Render();
    }
}
