// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DeadCode;

/// <summary>
/// <c>--self-test</c>: small sources held in <see cref="SelfTestSources"/>, compiled without a workspace. The rows of
/// their report must be exactly the expected ones, so a rule that stops working shows as a row too many or too few.
/// </summary>
internal static class SelfTest
{
    private static readonly string[] s_references = ["System.Private.CoreLib.dll", "System.Runtime.dll", "System.Console.dll"];

    public static int Run()
    {
        string root = Path.GetFullPath("/audit");
        CSharpCompilation engine = Compile("Audit.Engine", [],
            (Path.Combine(root, "engine/Sources.cs"), SelfTestSources.Engine),
            (Path.Combine(root, "engine/Generated.g.cs"), SelfTestSources.Generated));
        CSharpCompilation tests = Compile("Audit.Tests", [engine.ToMetadataReference()],
            (Path.Combine(root, "tests/Tests.cs"), SelfTestSources.Tests));

        string report = DeadCodeAudit.Run(new SourcePaths(root),
        [
            new AuditProject(engine, "engine/Audit.Engine.csproj", "Audit.Engine"),
            new AuditProject(tests, "tests/Audit.Tests.csproj", "Audit.Tests"),
        ]).Tsv;

        HashSet<string> rows = [.. report.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1)
            .Select(static line => line.Split('\t'))
            .Select(static cells => cells[0] + " " + cells[3])];
        List<string> failures =
        [
            .. engine.GetDiagnostics().Concat(tests.GetDiagnostics())
                .Where(static d => d.Severity == DiagnosticSeverity.Error)
                .Select(static d => "source does not compile: " + d),
            .. SelfTestSources.Rows.Where(row => !rows.Contains(row)).Select(static row => "no row " + row),
            .. rows.Where(row => !SelfTestSources.Rows.Contains(row)).Order(StringComparer.Ordinal).Select(static row => "unexpected row " + row),
        ];

        foreach (string failure in failures)
        {
            Console.Error.WriteLine("self-test: " + failure);
        }

        Console.Error.WriteLine(failures.Count == 0 ? "self-test: OK" : $"self-test: {failures.Count} failure(s)");
        return failures.Count == 0 ? 0 : 1;
    }

    private static CSharpCompilation Compile(string name, MetadataReference[] references, params (string Path, string Source)[] sources)
    {
        string runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        return CSharpCompilation.Create(
            name,
            sources.Select(static s => CSharpSyntaxTree.ParseText(s.Source, new CSharpParseOptions(LanguageVersion.Preview), s.Path)),
            [
                .. s_references.Select(file => (MetadataReference)MetadataReference.CreateFromFile(Path.Combine(runtime, file))),
                .. references,
            ],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }
}
