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
/// A test waits for a task one way. A limit of its own, often a few seconds, is met on a quiet machine and missed on a
/// loaded one, where the thread pool can be busy for longer than that. <c>Eventually.CompletesAsync</c> in
/// <c>tests/shared/Eventually.cs</c> has the one limit and says what did not happen.
/// </summary>
public sealed class TestWaitGuardTests
{
    private const string Shared = "tests/shared/Eventually.cs";

    private const string Process = "waits for a real server process, with a longer limit than Eventually has";

    // The waits that keep a limit of their own: how many each file has, and why. The list only shrinks.
    private static readonly Dictionary<string, (int Waits, string Reason)> s_own = new(StringComparer.Ordinal)
    {
        ["tests/desktop/Carbon.Desktop.Tests/ForgeSessionTests.cs"] = (1, "the limit is the subject: 200 ms must not be enough"),
        ["tests/server/Carbon.Host.Tests/HostBusyPortTests.cs"] = (1, Process),
        ["tests/server/Carbon.Host.Tests/HostProcess.cs"] = (1, Process),
        ["tests/server/Carbon.Host.Tests/HostRestartStateTests.cs"] = (3, Process),
        ["tests/server/Carbon.Host.Tests/HostSignalShutdownTests.cs"] = (2, Process),
        ["tests/server/Carbon.Host.Tests/HostWorldLockTests.cs"] = (4, Process),
        ["tests/server/Carbon.Host.Tests/OneWayRateLimitTests.cs"] = (1, Process),
        ["tests/server/Carbon.Host.Tests/PasswordChangeHostTests.cs"] = (2, Process),
        ["tests/server/Carbon.Host.Tests/ReportHostTests.cs"] = (2, Process),
        ["tests/server/Carbon.Host.Tests/SchemaTests.cs"] = (1, Process),
        ["tests/server/Carbon.Host.Tests/WorldSettingsTests.cs"] = (1, Process),
    };

    [Fact]
    public void Tests_WaitForATaskOnlyThroughEventually()
    {
        Dictionary<string, List<int>> found = Sources().Where(source => source.File != Shared)
            .Select(source => (source.File, Lines: FindTimedWaits(source.Text)))
            .Where(source => source.Lines.Count > 0)
            .ToDictionary(source => source.File, source => source.Lines, StringComparer.Ordinal);

        Violations.ShouldBeEmpty(
            found.Where(file => file.Value.Count > s_own.GetValueOrDefault(file.Key).Waits)
                .SelectMany(file => file.Value.Select(line => $"{file.Key}:{line}")),
            "wait with Carbon.Testing.Eventually.CompletesAsync(task, because), or add the file here with the reason");
        Violations.ShouldBeEmpty(
            s_own.Where(own => own.Value.Waits > (found.GetValueOrDefault(own.Key)?.Count ?? 0))
                .Select(own => $"{own.Key}: fewer than {own.Value.Waits} ({own.Value.Reason})"),
            "lower the count in the list: it only shrinks");
    }

    [Theory]
    [InlineData("class C { Task M(Task t) => t.WaitAsync(TimeSpan.FromSeconds(5)); }")]
    [InlineData("class C { Task M(Task t) => t.WaitAsync(System.TimeSpan.FromSeconds(5)); }")]
    [InlineData("class C { Task M(Task t, CancellationToken ct) => t.WaitAsync(TimeSpan.FromSeconds(5), ct); }")]
    [InlineData("class C { static readonly TimeSpan s_patience; Task M(Task t) => t.WaitAsync(s_patience); }")]
    [InlineData("class C { Task M(Task t, TimeSpan limit) => t.WaitAsync(limit); }")]
    [InlineData("class C { Task M(Task t) { var soon = TimeSpan.FromSeconds(1); return t.WaitAsync(soon); } }")]
    [InlineData("class C { Task M(Task t) => t.WaitAsync(Eventually.Limit); }")]
    public void WaitRule_WhenAWaitHasATimeLimit_ReportsIt(string source) => FindTimedWaits(source).Should().ContainSingle();

    [Theory]
    [InlineData("class C { Task M(Task t, CancellationToken ct) => t.WaitAsync(ct); }")]
    [InlineData("class C { Task M(SemaphoreSlim gate) => gate.WaitAsync(); }")]
    [InlineData("class C { Task M(Task t) => Eventually.CompletesAsync(t, \"it ends\"); }")]
    [InlineData("// t.WaitAsync(TimeSpan.FromSeconds(5))")]
    public void WaitRule_WhenAWaitHasNone_ReportsNothing(string source) => FindTimedWaits(source).Should().BeEmpty();

    private static IEnumerable<(string File, string Text)> Sources() =>
        RepositoryLayout.TrackedFiles("tests")
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal))
            .Select(file => (file, Path.Combine(RepositoryLayout.Root, file)))
            .Where(source => File.Exists(source.Item2))
            .Select(source => (source.file, File.ReadAllText(source.Item2)));

    // The lines of the calls of WaitAsync whose first argument is a time: TimeSpan.X(...), Eventually.Limit, or a name
    // the same file declares as a TimeSpan. A cancellation token is none of these.
    private static List<int> FindTimedWaits(string source)
    {
        SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();
        HashSet<string> times = new(StringComparer.Ordinal);
        foreach (SyntaxNode node in root.DescendantNodes())
        {
            switch (node)
            {
                case VariableDeclarationSyntax declaration:
                    times.UnionWith(declaration.Variables
                        .Where(variable => IsTimeType(declaration.Type) || IsTime(variable.Initializer?.Value))
                        .Select(variable => variable.Identifier.ValueText));
                    break;
                case ParameterSyntax parameter when IsTimeType(parameter.Type):
                    _ = times.Add(parameter.Identifier.ValueText);
                    break;
                case PropertyDeclarationSyntax property when IsTimeType(property.Type):
                    _ = times.Add(property.Identifier.ValueText);
                    break;
                default:
                    break;
            }
        }

        return
        [
            .. root.DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Where(call => call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "WaitAsync" })
                .Where(call => call.ArgumentList.Arguments is [var first, ..]
                    && (IsTime(first.Expression)
                        || (first.Expression is IdentifierNameSyntax name && times.Contains(name.Identifier.ValueText))))
                .Select(call => ((MemberAccessExpressionSyntax)call.Expression).Name.GetLocation().GetLineSpan().StartLinePosition.Line + 1),
        ];
    }

    private static bool IsTimeType(TypeSyntax? type) => type?.ToString() is "TimeSpan" or "TimeSpan?" or "System.TimeSpan";

    private static bool IsTime(ExpressionSyntax? value) =>
        value?.ToString() is { } text
        && (text.StartsWith("TimeSpan.", StringComparison.Ordinal)
            || text.StartsWith("System.TimeSpan.", StringComparison.Ordinal)
            || text == "Eventually.Limit");
}
