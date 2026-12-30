// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;
using Carbon.Application.World.Hosting;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-215: the feature areas of the application stop hanging on each other. An area is a namespace directly under
/// <c>Carbon.Application</c> or under <c>Carbon.Application.World</c>; two areas that name each other's types are a
/// pair, and the pairs listed in <c>AreaPairAllowlist.txt</c> only get fewer.
/// </summary>
public sealed class AreaDependencyTests
{
    private const string PairList = "tests/architecture/Carbon.Architecture.Tests/AreaPairAllowlist.txt";

    private const string Composition = "World.Hosting";
    private const string Shared = "World.Core";
    private const string Application = "server/Carbon.Application/";
    private const string TheWorld = "it is the composed world or holds it: it builds the composition and drives it";

    // ADR-215 D3: the files outside World/Hosting that may name a type in it. An entry says why.
    private static readonly Dictionary<string, string> s_nameTheComposition = new(StringComparer.Ordinal)
    {
        ["World/AuthoritativeWorld.cs"] = TheWorld,
        ["World/AuthoritativeWorldDependencies.cs"] = TheWorld,
        ["World/ConnectionPort.cs"] = TheWorld,
        ["World/WorldDirectory.cs"] = TheWorld,
        ["World/WorldSaveRounds.cs"] = TheWorld,
        ["World/WorldSessions.cs"] = TheWorld,
        ["World/WorldSet.cs"] = TheWorld,
    };

    private static readonly Lazy<IReadOnlySet<Use>> s_uses = new(() => Uses(ApplicationSources()));

    // One file's naming of a type that stands in another area.
    private sealed record Use(string From, string To, string File);

    [Fact]
    public void Areas_DoNotStartToNameEachOther() =>
        Violations.ShouldBeEmpty(
            Pairs(s_uses.Value).Except(ListedPairs()),
            "a new pair of areas that name each other (ADR-215 D4): move the piece that stands in the wrong area, or put a narrow interface where its user stands");

    [Fact]
    public void PairList_NamesOnlyPairsThatStillNameEachOther() =>
        Violations.ShouldBeEmpty(ListedPairs().Except(Pairs(s_uses.Value)), $"a pair that is broken leaves {PairList}");

    [Fact]
    public void SharedTypes_NameNoArea() =>
        Violations.ShouldBeEmpty(
            s_uses.Value.Where(use => use.From == Shared).Select(use => $"{use.File} names {use.To}"),
            "World/Core stands below the features (ADR-215 D2): give the type a narrower interface, or leave it with its area");

    [Fact]
    public void Features_DoNotNameTheComposition() =>
        Violations.ShouldBeEmpty(
            FilesNamingTheComposition().Except(s_nameTheComposition.Keys),
            "a feature does not name World/Hosting (ADR-215 D3): a shared type belongs in World/Core");

    [Fact]
    public void CompositionExceptions_AreStillNeeded() =>
        Violations.ShouldBeEmpty(
            s_nameTheComposition.Keys.Except(FilesNamingTheComposition()),
            "a file that no longer names World/Hosting leaves the exception list");

    [Fact]
    public void Rule_WhenTwoAreasNameEachOther_ReportsThePair() =>
        Assert.Equal(
            ["World.A <> World.B"],
            Pairs(Uses(Named(
            [
                "namespace Carbon.Application.World.A; using Carbon.Application.World.B; class One { Two? Other; }",
                "namespace Carbon.Application.World.B; using Carbon.Application.World.A; class Two { One? Other; }",
            ]))));

    [Fact]
    public void Rule_WhenAPropertyOnlyHasTheNameOfAType_ReportsNothing() =>
        Assert.Empty(Uses(Named(
        [
            "namespace Carbon.Application.World.A; class One { }",
            "namespace Carbon.Application.World.B; class Two { int One { get; set; } int Get() => this.One; }",
        ])));

    private static IEnumerable<string> FilesNamingTheComposition() =>
        s_uses.Value.Where(use => use.To == Composition).Select(use => use.File).Distinct().Order(StringComparer.Ordinal);

    private static IEnumerable<(string File, string Text)> Named(string[] sources) =>
        sources.Select((source, index) => ($"{index}.cs", source));

    private static List<string> ListedPairs() =>
        [.. File.ReadAllLines(Path.Combine(RepositoryLayout.Root, PairList)).Where(line => line.Length > 0 && !line.StartsWith('#'))];

    private static List<string> Pairs(IReadOnlySet<Use> uses)
    {
        HashSet<(string From, string To)> edges = [.. uses.Select(use => (use.From, use.To))];
        return [.. edges.Where(edge => string.CompareOrdinal(edge.From, edge.To) < 0 && edges.Contains((edge.To, edge.From)))
            .Select(edge => $"{edge.From} <> {edge.To}")
            .Order(StringComparer.Ordinal)];
    }

    private static IEnumerable<(string File, string Text)> ApplicationSources() =>
        RepositoryLayout.TrackedFiles("server/Carbon.Application")
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) && File.Exists(Path.Combine(RepositoryLayout.Root, file)))
            .Select(file => (file[Application.Length..], File.ReadAllText(Path.Combine(RepositoryLayout.Root, file))));

    // Which area names a type of which other one, as the compiler reads the names.
    private static HashSet<Use> Uses(IEnumerable<(string File, string Text)> sources)
    {
        List<SyntaxTree> trees = [.. sources.Select(source => CSharpSyntaxTree.ParseText(source.Text, path: source.File))];
        string platform = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        CSharpCompilation compilation = CSharpCompilation.Create(
            "Areas",
            trees,
            platform.Split(Path.PathSeparator)
                .Where(path => Path.GetFileName(path) != "Carbon.Application.dll")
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
            string from = Area(tree.GetRoot().DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString());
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
                    string to = Area(type.ContainingNamespace.ToDisplayString());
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
    private static string Area(string? space)
    {
        const string Root = "Carbon.Application.";
        if (space is null || !space.StartsWith(Root, StringComparison.Ordinal))
        {
            return string.Empty;
        }

        string[] parts = space[Root.Length..].Split('.');
        return parts[0] == "World" && parts.Length > 1 ? $"World.{parts[1]}" : parts[0];
    }
}
