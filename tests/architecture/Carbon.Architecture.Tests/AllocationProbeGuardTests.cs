// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// A byte is counted one way (prompt 269): a window counted by hand, often after a single warm-up call, takes in what the
/// runtime allocates once and so passes or fails with the tests that ran before it. <c>tests/shared/AllocationProbe.cs</c>
/// warms the code up, measures and reports what the runtime did; nothing else in <c>tests/</c> reads the counter.
/// </summary>
public sealed class AllocationProbeGuardTests
{
    private const string Probe = "tests/shared/AllocationProbe.cs";

    [Fact]
    public void Tests_CountAllocatedBytesOnlyThroughTheProbe() =>
        Violations.ShouldBeEmpty(
            Sources().Where(source => source.File != Probe)
                .SelectMany(source => FindCounterReads(source.Text).Select(line => $"{source.File}:{line}")),
            "measure with Carbon.Testing.AllocationProbe: Measure, or Start and Stop where the work cannot be repeated");

    [Fact]
    public void TheProbe_StillReadsTheCounter() =>
        FindCounterReads(Sources().Single(source => source.File == Probe).Text).Should().NotBeEmpty();

    [Theory]
    [InlineData("long before = GC.GetAllocatedBytesForCurrentThread();")]
    [InlineData("long before = System.GC.GetAllocatedBytesForCurrentThread();")]
    [InlineData("long before = GC.GetTotalAllocatedBytes(precise: true);")]
    [InlineData("Func<long> counter = GC.GetAllocatedBytesForCurrentThread;")]
    [InlineData("using static System.GC; class C { long B() => GetAllocatedBytesForCurrentThread(); }")]
    [InlineData("#if RELEASE\nclass C { long B() => GC.GetAllocatedBytesForCurrentThread(); }\n#endif")]
    public void CounterRule_WhenATestReadsIt_ReportsIt(string source) => FindCounterReads(source).Should().ContainSingle();

    [Fact]
    public void CounterRule_WhenTheNameStandsInTextOnly_ReportsNothing() =>
        FindCounterReads("// GC.GetAllocatedBytesForCurrentThread\nvar s = \"GC.GetTotalAllocatedBytes\";").Should().BeEmpty();

    private static IEnumerable<(string File, string Text)> Sources() =>
        RepositoryLayout.TrackedFiles("tests")
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal))
            .Select(file => (file, Path.Combine(RepositoryLayout.Root, file)))
            .Where(source => File.Exists(source.Item2))
            .Select(source => (source.file, File.ReadAllText(source.Item2)));

    // Names in code, not in comments or strings: the lines that read either of the runtime's allocation counters. Parsed
    // as the allocation guards are built, so a read under "#if RELEASE" is code.
    private static List<int> FindCounterReads(string source) =>
        [.. CSharpSyntaxTree.ParseText(source, CSharpParseOptions.Default.WithPreprocessorSymbols("RELEASE")).GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>()
            .Where(name => name.Identifier.ValueText is "GetAllocatedBytesForCurrentThread" or "GetTotalAllocatedBytes")
            .Select(name => name.GetLocation().GetLineSpan().StartLinePosition.Line + 1)];
}
