// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Networking.Core;

namespace Carbon.Architecture.Tests;

/// <summary>
/// <c>MultiplayerSession</c> keeps the connection, the lifecycle and the forwarding its
/// interfaces need; a feature is a class that owns its fields (ADR-111 D6, D8). This holds the files it may still
/// be written in, so it cannot grow back one partial file at a time, and keeps its features from depending on it.
/// </summary>
public sealed partial class MultiplayerSessionPartsTests
{
    private const string Folder = "desktop/Carbon.Desktop.Networking/Session/";

    private const int GameplayControllerMembers = 23;
    private const int WorldReadModelMembers = 89;

    /// <summary>The files that may declare a part of <c>MultiplayerSession</c>. The list only shrinks: do NOT add entries.</summary>
    private static readonly HashSet<string> s_parts = new(StringComparer.Ordinal)
    {
        Folder + "MultiplayerSession.cs",
        Folder + "MultiplayerSession.Actions.cs",
        Folder + "MultiplayerSession.Auth.cs",
        Folder + "MultiplayerSession.Config.cs",
    };

    [Fact]
    public void MultiplayerSession_ShouldNotGainAPartialFile()
    {
        Violations.ShouldBeEmpty(
            FindParts(DesktopSources()).Where(path => !s_parts.Contains(path)),
            "give the feature a class of its own that owns its fields (ADR-111 D6), e.g. <Area>Session, and keep at most " +
            "a forwarding member in an existing MultiplayerSession file");
    }

    [Fact]
    public void Parts_ShouldNotContainStaleEntries()
    {
        HashSet<string> found = [.. FindParts(DesktopSources())];
        Violations.ShouldBeEmpty(s_parts.Where(path => !found.Contains(path)), "a removed part must leave the list, so it cannot come back");
    }

    [Theory]
    [InlineData("public sealed partial class MultiplayerSession\n{\n}", true)]
    [InlineData("namespace X;\n\ninternal partial class MultiplayerSession : IDisposable { }", true)]
    [InlineData("partial class MultiplayerSession { }", true)]
    [InlineData("public sealed partial class MultiplayerSessionExtensions { }", false)]
    [InlineData("// a partial class MultiplayerSession must not come back", false)]
    public void FindParts_ReportsADeclarationByItsFile(string text, bool isPart)
    {
        string[] found = [.. FindParts([("New.cs", text)])];

        found.Should().Equal(isPart ? ["New.cs"] : []);
    }

    [Fact]
    public void SessionFeature_ShouldNeverTakeMultiplayerSession()
    {
        Violations.ShouldBeEmpty(
            FindFeaturesTakingTheSession(DesktopSources()),
            "pass the feature what it calls (the outbox, the feedback, another feature), not the whole MultiplayerSession (ADR-111)");
    }

    [Fact]
    public void SessionComposition_ShouldOnlyBeTakenByTheSessionAndItsPartingList()
    {
        Violations.ShouldBeEmpty(
            DesktopSources()
                .Where(s => !s.Path.Contains("MultiplayerSession", StringComparison.Ordinal))
                .Where(s => s.Path is not (Folder + "SessionComposition.cs") and not (Folder + "SessionPartingList.cs"))
                .Where(s => CompositionUseRegex().IsMatch(CommentRegex().Replace(s.Text, string.Empty)))
                .Select(s => s.Path),
            "give the class what it calls, not the whole composition of the session (ADR-111)");
    }

    [Theory]
    [InlineData("internal sealed class X(MultiplayerSession session) : SessionFeature { }", true)]
    [InlineData("internal sealed class X(SessionComposition parts) : SessionFeature { }", true)]
    [InlineData("internal sealed class X(SessionServices services) : SessionFeature { }", true)]
    [InlineData("internal sealed class X : SessionFeature\n{\n    private readonly MultiplayerSession _session;\n}", true)]
    [InlineData("internal sealed class X(PacketOutbox outbox) : SessionFeature, IThing { }", false)]
    [InlineData("/// <summary>Named by MultiplayerSession.</summary>\ninternal sealed class X : SessionFeature { }", false)]
    [InlineData("internal sealed class Window(MultiplayerSession session) { }", false)]
    public void FindFeaturesTakingTheSession_ReportsTheFeature(string text, bool takes)
    {
        string[] found = [.. FindFeaturesTakingTheSession([("New.cs", text)])];

        found.Should().Equal(takes ? ["New.cs"] : []);
    }

    /// <summary>
    /// What <c>MultiplayerSession</c> forwards one member at a time, its views included. Both numbers only shrink: a
    /// feature gets an interface of its own that its session implements, and one property that hands it out.
    /// </summary>
    [Theory]
    [InlineData("IGameplayController", GameplayControllerMembers)]
    [InlineData("IWorldReadModel", WorldReadModelMembers)]
    public void SessionInterface_ShouldOnlyShrink(string name, int limit)
    {
        Dictionary<string, string> sources = RepositoryLayout.Projects
            .Where(p => p.Layer == "desktop")
            .SelectMany(RepositoryLayout.SourceFiles)
            .Where(path => Path.GetFileName(path).StartsWith('I'))
            .GroupBy(path => Path.GetFileNameWithoutExtension(path), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => File.ReadAllText(g.First()), StringComparer.Ordinal);

        CountMembers(name, sources).Should().Be(
            limit,
            "a new feature gets its own interface and one property (ADR-111); when a member goes, lower the number");
    }

    [Theory]
    [InlineData("public interface IA\n{\n    void F();\n\n    int P { get; }\n}", 2)]
    [InlineData("public interface IA\n{\n    bool F(out (int X, int Y) at)\n    {\n        at = default;\n        return false;\n    }\n\n    bool P => true;\n}", 2)]
    [InlineData("public interface IA : IB\n{\n    // void Gone();\n    void F();\n}\npublic interface IB\n{\n    void G();\n}", 2)]
    public void CountMembers_CountsEachMemberOnce_InheritedOnesToo(string text, int members)
    {
        Dictionary<string, string> sources = new(StringComparer.Ordinal) { ["IA"] = text, ["IB"] = text };

        CountMembers("IA", sources).Should().Be(members);
    }

    private static int CountMembers(string name, IReadOnlyDictionary<string, string> sources)
    {
        if (!sources.TryGetValue(name, out string? source))
        {
            return 0;
        }

        string code = CommentRegex().Replace(source, string.Empty);
        Match declaration = Regex.Match(code, $@"\binterface\s+{name}\b(?<bases>[^{{]*)\{{", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        declaration.Success.Should().BeTrue($"{name}.cs declares {name}");

        int members = 0;
        foreach (string parent in declaration.Groups["bases"].Value.Split([':', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            members += CountMembers(parent, sources);
        }

        int braces = 0;
        for (int i = declaration.Index + declaration.Length; i < code.Length && braces >= 0; i++)
        {
            char next = code[i];
            if (next == '{')
            {
                braces++;
            }
            else if (next == '}')
            {
                braces--;
                members += braces == 0 ? 1 : 0;
            }
            else if (next == ';' && braces == 0)
            {
                members++;
            }
        }

        return members;
    }

    private static IEnumerable<string> FindFeaturesTakingTheSession(IEnumerable<(string Path, string Text)> sources) =>
        sources.Where(s => FeatureRegex().IsMatch(s.Text) && SessionUseRegex().IsMatch(CommentRegex().Replace(s.Text, string.Empty)))
            .Select(s => s.Path);

    private static IEnumerable<string> FindParts(IEnumerable<(string Path, string Text)> sources) =>
        sources.Where(s => PartRegex().IsMatch(s.Text)).Select(s => s.Path);

    private static IEnumerable<(string Path, string Text)> DesktopSources() =>
        RepositoryLayout.Projects
            .Where(p => p.Layer == "desktop")
            .SelectMany(RepositoryLayout.SourceFiles)
            .Select(path => (RepositoryLayout.Relative(path), File.ReadAllText(path)));

    [GeneratedRegex(@"^\s*(?:(?:public|internal|sealed|unsafe)\s+)*partial\s+class\s+MultiplayerSession\b", RegexOptions.Multiline)]
    private static partial Regex PartRegex();

    [GeneratedRegex(@"\bclass\s+\w+(?:\([^)]*\))?\s*:\s*SessionFeature\b")]
    private static partial Regex FeatureRegex();

    [GeneratedRegex(@"\bSessionComposition\b")]
    private static partial Regex CompositionUseRegex();

    [GeneratedRegex(@"\b(?:MultiplayerSession|SessionComposition|SessionCore|SessionCarried|SessionServices|SessionHero|SessionScene)\b")]
    private static partial Regex SessionUseRegex();

    [GeneratedRegex(@"//.*$", RegexOptions.Multiline)]
    private static partial Regex CommentRegex();
}
