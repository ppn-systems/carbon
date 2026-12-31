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
/// ADR-215, ADR-216, ADR-217 and ADR-220: the feature areas of a project stop hanging on each other. An area is a
/// namespace directly under the project's root namespace (for the application and the rendering also under
/// <c>World</c>), and the root namespace itself is one too; two areas that name each other's types are a pair, and the
/// pairs in the project's list only get fewer.
/// </summary>
public sealed class AreaDependencyTests
{
    private const string Lists = "tests/architecture/Carbon.Architecture.Tests/";
    private const string Server = "Carbon.Application";
    private const string BesideWorld = "Carbon.Application beside World";
    private const string RootArea = "(root)";
    private static readonly string[] s_guardedLayers = ["engine", "server", "desktop", "graphics"];
    private const string Networking = "Carbon.Desktop.Networking";
    private const string Hud = "Carbon.Desktop.Hud";
    private const string Rendering = "Carbon.Desktop.Rendering";
    private const string Serialization = "Serialization";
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
        // ADR-220 D4: the second level of the application, with everything under World as one area.
        [BesideWorld] = Plain("server", Server, list: "Server.BesideWorld"),
        ["Carbon.AI"] = Plain("engine", "Carbon.AI"),
        ["Carbon.Combat"] = Plain("engine", "Carbon.Combat"),
        ["Carbon.Configuration"] = Plain("engine", "Carbon.Configuration"),
        ["Carbon.Creatures"] = Plain("engine", "Carbon.Creatures", generated: Serialization, list: "Creatures"),
        ["Carbon.Data"] = Plain("engine", "Carbon.Data"),
        ["Carbon.Economy"] = Plain("engine", "Carbon.Economy", generated: Serialization),
        ["Carbon.Items"] = Plain("engine", "Carbon.Items", generated: Serialization),
        ["Carbon.Maps"] = Plain("engine", "Carbon.Maps"),
        ["Carbon.Physics"] = Plain("engine", "Carbon.Physics"),
        ["Carbon.Prediction"] = Plain("engine", "Carbon.Prediction"),
        ["Carbon.Primitives"] = Plain("engine", "Carbon.Primitives"),
        ["Carbon.Progression"] = Plain("engine", "Carbon.Progression", generated: Serialization),
        ["Carbon.Simulation"] = Plain("engine", "Carbon.Simulation"),
        ["Carbon.Social"] = Plain("engine", "Carbon.Social"),
        ["Carbon.Survival"] = Plain("engine", "Carbon.Survival", generated: Serialization),
        ["Carbon.Abstractions"] = Plain("server", "Carbon.Abstractions"),
        ["Carbon.Handlers"] = Plain("server", "Carbon.Handlers"),
        ["Carbon.Host"] = Plain("server", "Carbon.Host", list: "Host"),
        ["Carbon.Desktop"] = Plain("desktop", "Carbon.Desktop", list: "Desktop"),
        ["Carbon.Desktop.Abstractions"] = Plain("desktop", "Carbon.Desktop.Abstractions", list: "Desktop.Abstractions"),
        ["Carbon.Desktop.Audio"] = Plain("desktop", "Carbon.Desktop.Audio", list: "Desktop.Audio"),
        ["Carbon.Desktop.Ui"] = Plain("desktop", "Carbon.Desktop.Ui", list: "Desktop.Ui"),
        ["Carbon.Desktop.VectorArt"] = Plain("desktop", "Carbon.Desktop.VectorArt", list: "Desktop.VectorArt"),
        ["Carbon.Graphics.Animation"] = Plain("graphics", "Carbon.Graphics.Animation"),
        ["Carbon.Graphics.Assets"] = Plain("graphics", "Carbon.Graphics.Assets"),
        ["Carbon.Graphics.Audio"] = Plain("graphics", "Carbon.Graphics.Audio", list: "Graphics.Audio"),
        ["Carbon.Graphics.Batching"] = Plain("graphics", "Carbon.Graphics.Batching", list: "Graphics.Batching"),
        ["Carbon.Graphics.Fonts"] = Plain("graphics", "Carbon.Graphics.Fonts", list: "Graphics.Fonts"),
        ["Carbon.Graphics.OpenGL"] = Plain("graphics", "Carbon.Graphics.OpenGL", list: "Graphics.OpenGL"),
        ["Carbon.Graphics.Scenes"] = Plain("graphics", "Carbon.Graphics.Scenes", list: "Graphics.Scenes"),
        ["Carbon.Graphics.Ui"] = Plain("graphics", "Carbon.Graphics.Ui"),
        ["Carbon.Graphics.Windowing"] = Plain("graphics", "Carbon.Graphics.Windowing", list: "Graphics.Windowing"),
    };

    private static readonly ConcurrentDictionary<string, IReadOnlySet<Use>> s_uses = new(StringComparer.Ordinal);

    // What the guard knows of one project.
    private sealed record AreaRules(
        string Source,
        string Root,
        string? Nest,
        string? Shared,
        string? Composition,
        string? PairList,
        IReadOnlyDictionary<string, string> NameTheComposition,
        string? Generated = null);

    // One file's naming of a type that stands in another area, and whether that type is a generated JSON context.
    private sealed record Use(string From, string To, string File, string Type, bool IsContext);

    public static TheoryData<string> Projects => [.. s_projects.Keys];

    [Fact]
    public void EveryProjectOfTheFourLayers_IsInTheGuard() =>
        Violations.ShouldBeEmpty(
            ProjectsLeftOut(RepositoryLayout.Projects.Where(project => s_guardedLayers.Contains(project.Layer)).Select(project => project.RootNamespace)),
            "a project joins the guard of its areas (ADR-220 D1)");

    [Fact]
    public void Rule_WhenAProjectIsNotInTheGuard_NamesIt() =>
        Assert.Equal(["Carbon.Weather"], ProjectsLeftOut(["Carbon.Items", "Carbon.Weather"]));

    [Fact]
    public void Rule_WhenARootFileAndAnAreaNameEachOther_ReportsThePair()
    {
        AreaRules rules = Plain("graphics", "Carbon.Graphics.Audio");

        Assert.Equal(["(root) <> Mixing"], NewPairs(rules, Uses(rules, Named(
        [
            "namespace Carbon.Graphics.Audio; using Carbon.Graphics.Audio.Mixing; class Engine { Mix? Mix; }",
            "namespace Carbon.Graphics.Audio.Mixing; using Carbon.Graphics.Audio; class Mix { Engine? Owner; }",
        ])), []));
    }

    [Fact]
    public void Rule_WhenTheApplicationIsReadBesideWorld_CountsAllOfWorldAsOneArea()
    {
        (string File, string Text)[] sources =
        [.. Named(
        [
            "namespace Carbon.Application.Chat; using Carbon.Application.World.Mail; class Router { Post? Out; }",
            "namespace Carbon.Application.World.Mail; class Post { }",
            "namespace Carbon.Application.World.Admin; using Carbon.Application.Chat; class Kick { Router? Told; }",
        ])];

        Assert.Empty(NewPairs(s_projects[Server], Uses(s_projects[Server], sources), []));
        Assert.Equal(["Chat <> World"], NewPairs(s_projects[BesideWorld], Uses(s_projects[BesideWorld], sources), []));
    }

    [Theory]
    [MemberData(nameof(Projects))]
    public void Areas_DoNotStartToNameEachOther(string project) =>
        Violations.ShouldBeEmpty(
            NewPairs(s_projects[project], UsesOf(project), ListedPairs(project)),
            "a new pair of areas that name each other (ADR-215 D4): move the piece that stands in the wrong area, or put a narrow interface where its user stands");

    [Theory]
    [MemberData(nameof(Projects))]
    public void PairList_NamesOnlyPairsThatStillNameEachOther(string project) =>
        Violations.ShouldBeEmpty(
            StalePairs(s_projects[project], UsesOf(project), ListedPairs(project)),
            $"a pair that is broken leaves {s_projects[project].PairList}");

    [Theory]
    [MemberData(nameof(Projects))]
    public void SharedTypes_NameNoArea(string project) =>
        Violations.ShouldBeEmpty(
            UsesOf(project).Where(use => use.From == s_projects[project].Shared).Select(use => $"{use.File} names {use.To}"),
            "the shared area stands below the features (ADR-215 D2): give the type a narrower interface, or leave it with its area");

    [Theory]
    [MemberData(nameof(Projects))]
    public void GeneratedArea_IsNamedOnlyForItsContext(string project) =>
        Violations.ShouldBeEmpty(
            UsesOf(project).Where(use => IsMoreThanTheContext(s_projects[project], use)).Select(use => $"{use.File} names {use.Type}"),
            "from another area only the generated context is named (ADR-217 D3): give the type the area of its feature");

    [Theory]
    [MemberData(nameof(Projects))]
    public void GeneratedArea_HoldsOnlyTheContextAndWhatItUses(string project) =>
        Violations.ShouldBeEmpty(
            StrangersInTheGeneratedArea(s_projects[project], Sources(s_projects[project])),
            "the area of the generated context holds the context and what only it uses (ADR-217 D3): give the type the area of its feature");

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

        Assert.Equal([$"{Sample(rules, "A")} <> {Sample(rules, "B")}"], NewPairs(rules, Uses(rules, Cycle(rules)), []));
    }

    [Theory]
    [MemberData(nameof(Projects))]
    public void Rule_WhenAListedPairNamesOnlyOneWay_ReportsTheEntry(string project)
    {
        AreaRules rules = s_projects[project];
        string pair = $"{Sample(rules, "A")} <> {Sample(rules, "B")}";

        Assert.Equal([pair], StalePairs(rules, Uses(rules, Cycle(rules).Take(1)), [pair]));
        Assert.Empty(StalePairs(rules, Uses(rules, Cycle(rules)), [pair]));
    }

    [Fact]
    public void Rule_WhenTheGeneratedAreaAndALoaderNameEachOther_ReportsNoPair()
    {
        AreaRules rules = Plain("engine", "Carbon.Items", generated: Serialization);
        IReadOnlySet<Use> uses = Uses(rules, Named(
        [
            "namespace Carbon.Items.Serialization; using Carbon.Items.Sets; class SetsJsonContext : System.Text.Json.Serialization.JsonSerializerContext { Set? Document; }",
            "namespace Carbon.Items.Sets; using Carbon.Items.Serialization; class Set { SetsJsonContext? Context; Codec? Other; }",
            "namespace Carbon.Items.Serialization; class Codec { }",
        ]));

        Assert.Empty(NewPairs(rules, uses, []));
        Assert.Equal(["Codec"], StrangersInTheGeneratedArea(rules, Named(
        [
            "namespace Carbon.Items.Serialization; class SetsJsonContext : System.Text.Json.Serialization.JsonSerializerContext { Converter? Used; }",
            "namespace Carbon.Items.Serialization; class Converter { }",
            "namespace Carbon.Items.Serialization; class Codec { }",
        ])));
        Assert.Equal(["Codec"], uses.Where(use => IsMoreThanTheContext(rules, use)).Select(use => use.Type));
    }

    [Fact]
    public void Rule_WhenAClassIsOnlyNamedLikeAJsonContext_RefusesIt()
    {
        AreaRules rules = Plain("engine", "Carbon.Items", generated: Serialization);
        (string File, string Text)[] sources =
        [.. Named(
        [
            "namespace Carbon.Items.Serialization; class SetsJsonContext { }",
            "namespace Carbon.Items.Sets; using Carbon.Items.Serialization; class Set { SetsJsonContext? Context; }",
        ])];

        Assert.Equal(["SetsJsonContext"], StrangersInTheGeneratedArea(rules, sources));
        Assert.Equal(["SetsJsonContext"], Uses(rules, sources).Where(use => IsMoreThanTheContext(rules, use)).Select(use => use.Type));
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

    // A project that needs no shared area and no composition (ADR-217 D2, ADR-220 D3).
    private static AreaRules Plain(string layer, string project, string? generated = null, string? list = null) =>
        new(
            $"{layer}/{project}",
            project,
            Nest: null,
            Shared: null,
            Composition: null,
            PairList: list is null ? null : $"{Lists}AreaPairAllowlist.{list}.txt",
            NameTheComposition: new Dictionary<string, string>(StringComparer.Ordinal),
            Generated: generated);

    private static IEnumerable<string> ProjectsLeftOut(IEnumerable<string> projects) => projects.Except(s_projects.Keys).Order(StringComparer.Ordinal);

    // The types declared in the generated area that are neither a context nor named by another file of the area.
    private static List<string> StrangersInTheGeneratedArea(AreaRules rules, IEnumerable<(string File, string Text)> sources)
    {
        if (rules.Generated is null)
        {
            return [];
        }

        CSharpCompilation compilation = Compile(rules, sources);
        List<SyntaxNode> area = [.. compilation.SyntaxTrees.Select(tree => tree.GetRoot())
            .Where(root => Area(rules, root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString()) == rules.Generated)];
        return [.. area.SelectMany(root => root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>()
                .Where(type => type.Parent is BaseNamespaceDeclarationSyntax && !IsContext(compilation.GetSemanticModel(type.SyntaxTree).GetDeclaredSymbol(type)))
                .Where(type => !area.Any(other => other != root && other.DescendantNodes().OfType<SimpleNameSyntax>().Any(name => name.Identifier.ValueText == type.Identifier.ValueText)))
                .Select(type => type.Identifier.ValueText))
            .Order(StringComparer.Ordinal)];
    }

    // A generated JSON context is known by what it derives from, not by how it is named.
    private static bool IsContext(INamedTypeSymbol? type)
    {
        for (INamedTypeSymbol? parent = type?.BaseType; parent is not null; parent = parent.BaseType)
        {
            if (parent.ToDisplayString() == "System.Text.Json.Serialization.JsonSerializerContext")
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsMoreThanTheContext(AreaRules rules, Use use) =>
        use.To == rules.Generated && !use.IsContext;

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
        s_projects[project].PairList is not { } list
            ? []
            : [.. File.ReadAllLines(Path.Combine(RepositoryLayout.Root, list)).Where(line => line.Length > 0 && !line.StartsWith('#'))];

    private static IEnumerable<string> NewPairs(AreaRules rules, IReadOnlySet<Use> uses, IEnumerable<string> listed) =>
        Pairs(rules, uses).Except(listed);

    private static IEnumerable<string> StalePairs(AreaRules rules, IReadOnlySet<Use> uses, IEnumerable<string> listed) =>
        listed.Except(Pairs(rules, uses));

    // The area of the generated context is no partner: it has to name every document, and each loader has to name it.
    private static List<string> Pairs(AreaRules rules, IReadOnlySet<Use> uses)
    {
        HashSet<(string From, string To)> edges = [.. uses.Where(use => use.From != rules.Generated && use.To != rules.Generated).Select(use => (use.From, use.To))];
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

    private static CSharpCompilation Compile(AreaRules rules, IEnumerable<(string File, string Text)> sources)
    {
        string platform = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        return CSharpCompilation.Create(
            "Areas",
            sources.Select(source => CSharpSyntaxTree.ParseText(source.Text, path: source.File)),
            platform.Split(Path.PathSeparator)
                .Where(path => Path.GetFileName(path) != rules.Root + ".dll")
                .Select(path => MetadataReference.CreateFromFile(path)));
    }

    // Which area names a type of which other one, as the compiler reads the names.
    private static HashSet<Use> Uses(AreaRules rules, IEnumerable<(string File, string Text)> sources)
    {
        CSharpCompilation compilation = Compile(rules, sources);
        IReadOnlyList<SyntaxTree> trees = [.. compilation.SyntaxTrees];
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
                        _ = uses.Add(new Use(from, to, tree.FilePath, type.Name, IsContext(type)));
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
        if (space == rules.Root)
        {
            return RootArea;
        }

        if (space is null || !space.StartsWith(root, StringComparison.Ordinal))
        {
            return string.Empty;
        }

        string[] parts = space[root.Length..].Split('.');
        return parts[0] == rules.Nest && parts.Length > 1 ? $"{parts[0]}.{parts[1]}" : parts[0];
    }
}
