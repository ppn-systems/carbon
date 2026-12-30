// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-215 and ADR-216: the feature areas of a project stop hanging on each other. An area is a namespace directly under
/// the project's root namespace (for the application and the rendering also under <c>World</c>);
/// two areas that name each other's types are a pair, and the pairs in the project's list only get fewer.
/// </summary>
public sealed class AreaDependencyTests
{
    private const string Lists = "tests/architecture/Carbon.Architecture.Tests/";
    private const string Server = "Carbon.Application";
    private const string Networking = "Carbon.Desktop.Networking";
    private const string Hud = "Carbon.Desktop.Hud";
    private const string Rendering = "Carbon.Desktop.Rendering";
    private const string TheWorld = "it is the composed world or holds it: it builds the composition and drives it";

    private static readonly Dictionary<string, AreaRules> s_projects = new(StringComparer.Ordinal)
    {
        [Server] = new(
            "server/Carbon.Application",
            Server,
            Nest: "World",
            Shared: "World.Core",
            Composition: "World.Hosting",
            PairList: Lists + "AreaPairAllowlist.txt",
            // ADR-215 D3: the files outside World/Hosting that may name a type in it. An entry says why.
            NameTheComposition: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["World/AuthoritativeWorld.cs"] = TheWorld,
                ["World/AuthoritativeWorldDependencies.cs"] = TheWorld,
                ["World/ConnectionPort.cs"] = TheWorld,
                ["World/WorldDirectory.cs"] = TheWorld,
                ["World/WorldSaveRounds.cs"] = TheWorld,
                ["World/WorldSessions.cs"] = TheWorld,
                ["World/WorldSet.cs"] = TheWorld,
            }),
        [Networking] = new(
            "desktop/Carbon.Desktop.Networking",
            Networking,
            Nest: null,
            Shared: "Core",
            Composition: "Session",
            PairList: Lists + "AreaPairAllowlist.Desktop.Networking.txt",
            NameTheComposition: new Dictionary<string, string>(StringComparer.Ordinal)),
        [Hud] = new(
            "desktop/Carbon.Desktop.Hud",
            Hud,
            Nest: null,
            Shared: "Common",
            Composition: "Composition",
            PairList: Lists + "AreaPairAllowlist.Desktop.Hud.txt",
            NameTheComposition: new Dictionary<string, string>(StringComparer.Ordinal)),
        [Rendering] = new(
            "desktop/Carbon.Desktop.Rendering",
            Rendering,
            Nest: "World",
            Shared: "Common",
            Composition: "Composition",
            PairList: Lists + "AreaPairAllowlist.Desktop.Rendering.txt",
            NameTheComposition: new Dictionary<string, string>(StringComparer.Ordinal)),
    };

    private static readonly ConcurrentDictionary<string, IReadOnlySet<Use>> s_uses = new(StringComparer.Ordinal);

    // What the guard knows of one project.
    private sealed record AreaRules(
        string Source,
        string Root,
        string? Nest,
        string Shared,
        string Composition,
        string PairList,
        IReadOnlyDictionary<string, string> NameTheComposition);

    // One file's naming of a type that stands in another area.
    private sealed record Use(string From, string To, string File);

    public static TheoryData<string> Projects => [.. s_projects.Keys];

    [Theory]
    [MemberData(nameof(Projects))]
    public void Areas_DoNotStartToNameEachOther(string project) =>
        Violations.ShouldBeEmpty(
            NewPairs(UsesOf(project), ListedPairs(project)),
            "a new pair of areas that name each other (ADR-215 D4): move the piece that stands in the wrong area, or put a narrow interface where its user stands");

    [Theory]
    [MemberData(nameof(Projects))]
    public void PairList_NamesOnlyPairsThatStillNameEachOther(string project) =>
        Violations.ShouldBeEmpty(
            StalePairs(UsesOf(project), ListedPairs(project)),
            $"a pair that is broken leaves {s_projects[project].PairList}");

    [Theory]
    [MemberData(nameof(Projects))]
    public void SharedTypes_NameNoArea(string project) =>
        Violations.ShouldBeEmpty(
            UsesOf(project).Where(use => use.From == s_projects[project].Shared).Select(use => $"{use.File} names {use.To}"),
            "the shared area stands below the features (ADR-215 D2): give the type a narrower interface, or leave it with its area");

    [Theory]
    [MemberData(nameof(Projects))]
    public void Features_DoNotNameTheComposition(string project) =>
        Violations.ShouldBeEmpty(
            FilesNamingTheComposition(project).Except(s_projects[project].NameTheComposition.Keys),
            "a feature does not name the composition (ADR-215 D3): a shared type belongs in the shared area");

    [Theory]
    [MemberData(nameof(Projects))]
    public void CompositionExceptions_AreStillNeeded(string project) =>
        Violations.ShouldBeEmpty(
            s_projects[project].NameTheComposition.Keys.Except(FilesNamingTheComposition(project)),
            "a file that no longer names the composition leaves the exception list");

    [Theory]
    [MemberData(nameof(Projects))]
    public void Rule_WhenTwoAreasNameEachOtherAndTheListDoesNot_ReportsThePair(string project)
    {
        AreaRules rules = s_projects[project];

        Assert.Equal([$"{Sample(rules, "A")} <> {Sample(rules, "B")}"], NewPairs(Uses(rules, Cycle(rules)), []));
    }

    [Theory]
    [MemberData(nameof(Projects))]
    public void Rule_WhenAListedPairNamesOnlyOneWay_ReportsTheEntry(string project)
    {
        AreaRules rules = s_projects[project];
        string pair = $"{Sample(rules, "A")} <> {Sample(rules, "B")}";

        Assert.Equal([pair], StalePairs(Uses(rules, Cycle(rules).Take(1)), [pair]));
        Assert.Empty(StalePairs(Uses(rules, Cycle(rules)), [pair]));
    }

    [Theory]
    [MemberData(nameof(Projects))]
    public void Rule_WhenAPropertyOnlyHasTheNameOfAType_ReportsNothing(string project)
    {
        AreaRules rules = s_projects[project];

        Assert.Empty(Uses(rules, Named(
        [
            $"namespace {rules.Root}.{Sample(rules, "A")}; class One {{ }}",
            $"namespace {rules.Root}.{Sample(rules, "B")}; class Two {{ int One {{ get; set; }} int Get() => this.One; }}",
        ])));
    }

    private static string Sample(AreaRules rules, string name) => rules.Nest is null ? name : $"{rules.Nest}.{name}";

    private static IEnumerable<(string File, string Text)> Cycle(AreaRules rules)
    {
        string a = $"{rules.Root}.{Sample(rules, "A")}";
        string b = $"{rules.Root}.{Sample(rules, "B")}";
        return Named(
        [
            $"namespace {a}; using {b}; class One {{ Two? Other; }}",
            $"namespace {b}; using {a}; class Two {{ One? Other; }}",
        ]);
    }

    private static IEnumerable<string> FilesNamingTheComposition(string project) =>
        UsesOf(project).Where(use => use.To == s_projects[project].Composition).Select(use => use.File).Distinct().Order(StringComparer.Ordinal);

    private static IEnumerable<(string File, string Text)> Named(string[] sources) =>
        sources.Select((source, index) => ($"{index}.cs", source));

    private static List<string> ListedPairs(string project) =>
    [
        .. File.ReadAllLines(Path.Combine(RepositoryLayout.Root, s_projects[project].PairList))
            .Where(line => line.Length > 0 && !line.StartsWith('#')),
    ];

    private static IEnumerable<string> NewPairs(IReadOnlySet<Use> uses, IEnumerable<string> listed) => Pairs(uses).Except(listed);

    private static IEnumerable<string> StalePairs(IReadOnlySet<Use> uses, IEnumerable<string> listed) => listed.Except(Pairs(uses));

    private static List<string> Pairs(IReadOnlySet<Use> uses)
    {
        HashSet<(string From, string To)> edges = [.. uses.Select(use => (use.From, use.To))];
        return [.. edges.Where(edge => string.CompareOrdinal(edge.From, edge.To) < 0 && edges.Contains((edge.To, edge.From)))
            .Select(edge => $"{edge.From} <> {edge.To}")
            .Order(StringComparer.Ordinal)];
    }

    private static IReadOnlySet<Use> UsesOf(string project) =>
        s_uses.GetOrAdd(project, static name => Uses(s_projects[name], Sources(s_projects[name])));

    private static IEnumerable<(string File, string Text)> Sources(AreaRules rules) =>
        RepositoryLayout.TrackedFiles(rules.Source)
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) && File.Exists(Path.Combine(RepositoryLayout.Root, file)))
            .Select(file => (file[(rules.Source.Length + 1)..], File.ReadAllText(Path.Combine(RepositoryLayout.Root, file))));

    // Which area names a type of which other one, as the compiler reads the names.
    private static HashSet<Use> Uses(AreaRules rules, IEnumerable<(string File, string Text)> sources)
    {
        List<SyntaxTree> trees = [.. sources.Select(source => CSharpSyntaxTree.ParseText(source.Text, path: source.File))];
        string platform = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        CSharpCompilation compilation = CSharpCompilation.Create(
            "Areas",
            trees,
            platform.Split(Path.PathSeparator)
                .Where(path => Path.GetFileName(path) != rules.Root + ".dll")
                .Select(path => MetadataReference.CreateFromFile(path)));
        HashSet<string> declared = [.. trees.SelectMany(tree => tree.GetRoot().DescendantNodes())
            .Select(node => node switch
            {
                BaseTypeDeclarationSyntax type => type.Identifier.ValueText,
                DelegateDeclarationSyntax handler => handler.Identifier.ValueText,
                _ => string.Empty,
            })];

        HashSet<Use> uses = [];
        foreach (SyntaxTree tree in trees)
        {
            SemanticModel model = compilation.GetSemanticModel(tree);
            string from = Area(rules, tree.GetRoot().DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString());
            foreach (SimpleNameSyntax name in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
            {
                if (!declared.Contains(name.Identifier.ValueText))
                {
                    continue;
                }

                SymbolInfo info = model.GetSymbolInfo(name);
                ISymbol? symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
                if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor)
                {
                    symbol = constructor.ContainingType;
                }

                if (symbol is INamedTypeSymbol type && type.Locations.Any(location => location.IsInSource))
                {
                    string to = Area(rules, type.ContainingNamespace.ToDisplayString());
                    if (from.Length > 0 && to.Length > 0 && from != to)
                    {
                        _ = uses.Add(new Use(from, to, tree.FilePath));
                    }
                }
            }
        }

        return uses;
    }

    // "Carbon.Application.World.Hosting.Composition" counts to "World.Hosting".
    private static string Area(AreaRules rules, string? space)
    {
        string root = rules.Root + ".";
        if (space is null || !space.StartsWith(root, StringComparison.Ordinal))
        {
            return string.Empty;
        }

        string[] parts = space[root.Length..].Split('.');
        return parts[0] == rules.Nest && parts.Length > 1 ? $"{parts[0]}.{parts[1]}" : parts[0];
    }
}
