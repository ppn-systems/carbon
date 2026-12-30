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
using Carbon.Application.World.Hosting;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-111: a world feature is a class of its own. The list of partial files of <c>AuthoritativeWorld</c> may only
/// shrink (D8), and a class in a feature folder never holds the world or the world directory (D3).
/// ADR-130: the world lends itself to nobody, so what still ties features to it is counted, and the counts only shrink.
/// </summary>
public sealed class WorldCompositionTests
{
    private const string WorldFolder = "server/Carbon.Application/World";

    /// <summary>The slots of what worlds share are filled from outside, so they close no cycle of one world.</summary>
    private const string SharedSlots = "/Hosting/SharedWorldState.cs";

    /// <summary>
    /// The slots that may stand there. The host fills each of them, but <c>EveryWorld</c>, which the directory fills.
    /// A slot that only one world's construction needs is a cycle and is counted, not listed here.
    /// </summary>
    private static readonly string[] s_sharedSlots =
    [
        "AchievementStorage", "Achievements", "BlockList", "EveryWorld", "LifecycleObserver", "Notices", "Parties",
        "PartyHeartbeat", "PartyRoster", "Presence", "SystemMail",
    ];

    /// <summary>
    /// Who may name the finished parts of a world or the areas that make them: the parts themselves, the composition, the
    /// tick order and the world with its ports. Anybody else would look services up there (ADR-111 D3).
    /// </summary>
    private static readonly string[] s_compositionTypes =
    [
        "WorldFeatures",
        .. SourceFiles(WorldFolder + "/Hosting/Composition").Select(file => Path.GetFileNameWithoutExtension(file)),
    ];

    private static readonly string[] s_compositionReaders =
    [
        WorldFolder + "/AuthoritativeWorld.cs",
        // The connection port looks a world up and takes one port out of its parts (ADR-130 D3).
        WorldFolder + "/ConnectionPort.cs",
        "server/Carbon.Host/Composition/WorldPorts.cs",
        WorldFolder + "/Hosting/Composition/",
        WorldFolder + "/Hosting/WorldFeatures.cs",
        WorldFolder + "/Hosting/WorldTickOrder.cs",
    ];

    /// <summary>Remove a name when its file goes. A new feature is a class in its folder, not a new name here.</summary>
    private static readonly string[] s_partialFiles = [];

    /// <summary>
    /// What builds, ticks, stops and crosses the worlds holds them, each for the duty beside its name; none is a feature of
    /// one world. It grows only by a class that takes over a duty of the directory.
    /// </summary>
    private static readonly string[] s_worldHolders =
    [
        WorldFolder + "/FastTravel/WorldFastTravelRouter.cs", // moves a player between worlds by waystone, bed or portal
        WorldFolder + "/WorldArenas.cs", // ties the tower, the rift and the guild war to the worlds
        WorldFolder + "/WorldDirectory.cs", // holds the worlds and ticks them
        WorldFolder + "/WorldLoader.cs", // reads every world back from the stores
        WorldFolder + "/WorldOperatorDesk.cs", // hands what an operator asks to the world it is about
        WorldFolder + "/WorldSaveRounds.cs", // saves all worlds, one round at a time
        WorldFolder + "/WorldSessions.cs", // knows who plays in which world
        WorldFolder + "/WorldSet.cs", // builds the worlds from the catalogue
        WorldFolder + "/WorldShutdown.cs", // stops every world
        WorldFolder + "/WorldTransfers.cs", // moves a player from one world to another
    ];

    /// <summary>
    /// Interfaces <c>AuthoritativeWorld</c> implements, those it inherits through another one of <c>server/</c>
    /// included. May only shrink (ADR-130 D4).
    /// </summary>
    private const int WorldInterfaces = 0;

    /// <summary>Times a constructor or a <c>Compose…</c> method of <c>AuthoritativeWorld</c> passes <c>this</c> on. May only shrink (ADR-130 D4).</summary>
    private const int WorldPassesItself = 0;

    /// <summary>
    /// Cycles of one world's construction that are closed with <c>Late&lt;T&gt;</c>. May only shrink (ADR-130 D2). Part 3 of
    /// prompt 164 raised it once, from 2: five cycles that closures over unbuilt fields had hidden are now counted. Prompt 288 took
    /// the quest one away. Prompt 168 raised it from 6 for two more that closures over unfilled areas had hidden; prompt 302
    /// took one of them away again. Prompt 343 took away the eyes of monsters: the rain they ask about is built with the
    /// ground. Prompt 342 took away the duels' bouts: what readies a duelist is built before the duels.
    /// </summary>
    private const int WorldLateCycles = 5;

    /// <summary>
    /// The types under <c>server/</c> that are split into more than one file, and into how many. Source generators'
    /// one-file partials are not splits. A number may only shrink, and a type of one file leaves the table (ADR-130 D4).
    /// The world's own files are listed by name above.
    /// </summary>
    private static readonly SortedDictionary<string, int> s_splitTypes = new(StringComparer.Ordinal);

    [Fact]
    public void AuthoritativeWorld_Interfaces_ShouldOnlyShrink() =>
        CountWorldInterfaces(SourceFiles("server").Select(File.ReadAllText)).Should().Be(
            WorldInterfaces,
            "a feature takes the class that owns what it needs (ADR-130 D1); after removing an interface, lower the number");

    [Fact]
    public void WorldCycles_ClosedLate_ShouldOnlyShrink() =>
        SourceFiles(WorldFolder)
            .Where(file => !RepositoryLayout.Relative(file).EndsWith(SharedSlots, StringComparison.Ordinal))
            .SelectMany(File.ReadAllLines)
            .Count(line => line.Contains("Late<", StringComparison.Ordinal) &&
                (line.EndsWith("= new();", StringComparison.Ordinal) || line.EndsWith("{ get; }", StringComparison.Ordinal)))
            .Should().Be(
            WorldLateCycles,
            "a feature takes what it needs when it is built, and only a cycle waits for it (ADR-130 D2)");

    [Fact]
    public void SharedSlots_ShouldBeTheListedOnes() =>
        CSharpSyntaxTree.ParseText(File.ReadAllText(SourceFiles(WorldFolder)
                .Single(file => RepositoryLayout.Relative(file).EndsWith(SharedSlots, StringComparison.Ordinal))))
            .GetRoot().DescendantNodes().OfType<PropertyDeclarationSyntax>()
            .Where(property => property.Type is GenericNameSyntax { Identifier.ValueText: "Late" })
            .Select(property => property.Identifier.ValueText)
            .Should().BeEquivalentTo(s_sharedSlots, "a late slot there is not counted as a cycle, so each is named");

    [Fact]
    public void AuthoritativeWorld_Constructor_ShouldPassItselfOnLessAndLess() =>
        SourceFiles(WorldFolder).Sum(file => CountPassedThis(File.ReadAllText(file))).Should().Be(
            WorldPassesItself,
            "the world is no dependency of a feature (ADR-130 D1); after removing one, lower the number");

    [Fact]
    public void SplitTypes_UnderServer_ShouldOnlyShrink()
    {
        Dictionary<string, int> found = CountSplitTypes(SourceFiles("server").Select(File.ReadAllText));
        found.Remove("AuthoritativeWorld");

        Violations.ShouldBeEmpty(
            found.OrderBy(type => type.Key, StringComparer.Ordinal)
                .Where(type => type.Value != s_splitTypes.GetValueOrDefault(type.Key))
                .Select(type => $"{type.Key}: {type.Value} files, listed {s_splitTypes.GetValueOrDefault(type.Key)}")
                .Concat(s_splitTypes.Keys.Except(found.Keys, StringComparer.Ordinal).Select(name => $"{name}: no longer split")),
            "more partial files are not a split (ADR-130 D4): make a class; after removing a file, lower the number");
    }

    [Fact]
    public void WorldInterfaceRule_WhenTwoFilesDeclareTheWorld_CountsBothBaseLists() =>
        CountWorldInterfaces(
            [
                "public sealed partial class AuthoritativeWorld : IDisposable, IWorldClock { }",
                "public sealed partial class AuthoritativeWorld : Abstractions.IRain { }",
                "public sealed class Other : IRain { }",
            ]).Should().Be(3);

    [Fact]
    public void WorldInterfaceRule_WhenAnInterfaceInheritsOthers_CountsEachOnce() =>
        CountWorldInterfaces(
            [
                "public sealed class AuthoritativeWorld : IAll, IRain { }",
                "public interface IAll : IClock, IRain { }",
                "public interface IClock : ITick { }",
                "public interface IElsewhere : INever { }",
            ]).Should().Be(4);

    [Theory]
    [InlineData("class AuthoritativeWorld { AuthoritativeWorld() { _a = new A(this, this.Size); } }", 1)]
    [InlineData("class AuthoritativeWorld { AuthoritativeWorld() { _a = new A(x => this.Do(x), this) { Owner = this }; } }", 2)]
    [InlineData("class AuthoritativeWorld { void Later() => Use(this); }", 0)]
    [InlineData("class AuthoritativeWorld { Parts ComposeParts() => new(this, this.Size); }", 1)]
    [InlineData("class Other { Other() => Use(this); void ComposeParts() => Use(this); }", 0)]
    public void PassedThisRule_CountsOnlyWhatTheCompositionHandsOut(string source, int expected) =>
        CountPassedThis(source).Should().Be(expected);

    [Fact]
    public void SplitTypeRule_CountsFilesNotDeclarations() =>
        CountSplitTypes(["partial class A { } partial class A { }", "partial record struct A { }", "partial class B { }", "class C { }"])
            .Should().Equal(new Dictionary<string, int> { ["A"] = 2 });

    [Fact]
    public void AuthoritativeWorld_PartialFiles_ShouldBeExactlyTheListedOnes()
    {
        string[] found = [.. SourceFiles("server")
            .Where(file => DeclaresPartialWorld(File.ReadAllText(file)))
            .Select(file => Path.GetFileName(file))];

        Violations.ShouldBeEmpty(
            found.Except(s_partialFiles, StringComparer.Ordinal),
            "a world feature is a class in its own folder that the world composes (ADR-111 D1), not one more partial file");
        Violations.ShouldBeEmpty(
            s_partialFiles.Except(found, StringComparer.Ordinal),
            "the file is gone, so take it off the list: the list may only shrink (ADR-111 D8)");
    }

    [Fact]
    public void WorldClasses_ShouldNotHoldTheWorld()
    {
        Violations.ShouldBeEmpty(
            SourceFiles(WorldFolder)
                .Select(RepositoryLayout.Relative)
                .Where(file => !s_worldHolders.Contains(file))
                .SelectMany(file => FindWorldHolders(File.ReadAllText(Path.Combine(RepositoryLayout.Root, file))).Select(name => $"{file}: {name}")),
            "take the services you need, or a narrow interface from World/Hosting (ADR-111 D3)");
    }

    [Fact]
    public void FinishedParts_ShouldBeNamedOnlyByTheComposition() =>
        Violations.ShouldBeEmpty(
            SourceFiles("server")
                .Where(file => NamesCompositionTypes(File.ReadAllText(file)))
                .Select(RepositoryLayout.Relative)
                .Where(file => !s_compositionReaders.Any(reader => file.StartsWith(reader, StringComparison.Ordinal))),
            "a feature takes in its constructor what it calls; the finished parts are no place to look services up (ADR-111 D3)");

    [Theory]
    [InlineData("class Feature(WorldFeatures parts) { }", true)]
    [InlineData("class Feature(CharacterParts character) { }", true)]
    [InlineData("class Feature { void Use(object o) => ((Hosting.Composition.WorldBlueprint)o).ToString(); }", true)]
    [InlineData("/// <see cref=\"WorldFeatures\"/>\nclass Feature { string Name = \"WorldFeatures\"; }", false)]
    public void CompositionTypeRule_SeesTheTypeAndNotTheWord(string source, bool expected) =>
        NamesCompositionTypes(source).Should().Be(expected);

    [Theory]
    [InlineData("class Feature(AuthoritativeWorld world) { }", "world")]
    [InlineData("class Feature { public Feature(WorldDirectory directory) { } }", "directory")]
    [InlineData("class Feature { private readonly AuthoritativeWorld? _world; }", "_world")]
    [InlineData("class Feature { private Func<AuthoritativeWorld> _resolve = null!; }", "_resolve")]
    [InlineData("class Feature { internal World.AuthoritativeWorld Owner { get; } = null!; }", "Owner")]
    public void FeatureFolderRule_WhenAClassHoldsTheWorld_ReportsIt(string source, string expected) =>
        FindWorldHolders(source).Should().Equal(expected);

    [Fact]
    public void FeatureFolderRule_WhenAClassTakesANarrowInterface_ReportsNothing() =>
        FindWorldHolders("class Feature(IWorldClock clock) { private readonly IWorldClock _clock = clock; }").Should().BeEmpty();

    [Fact]
    public void PartialFileRule_WhenASourceDeclaresTheWorld_SeesIt()
    {
        DeclaresPartialWorld("public sealed partial class AuthoritativeWorld { }").Should().BeTrue();
        DeclaresPartialWorld("internal sealed class AuthoritativeWorldDependencies { }").Should().BeFalse();
    }

    private static bool NamesCompositionTypes(string source) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<SimpleNameSyntax>()
            .Any(name => s_compositionTypes.Contains(name.Identifier.ValueText, StringComparer.Ordinal));

    private static IEnumerable<ClassDeclarationSyntax> WorldDeclarations(string source) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Where(type => type.Identifier.ValueText == "AuthoritativeWorld");

    private static int CountWorldInterfaces(IEnumerable<string> sources)
    {
        string[] texts = [.. sources];
        ILookup<string, string> inherited = texts
            .SelectMany(text => CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            .SelectMany(type => InterfaceNames(type).Select(name => (Type: type.Identifier.ValueText, Base: name)))
            .ToLookup(pair => pair.Type, pair => pair.Base, StringComparer.Ordinal);

        HashSet<string> found = new(StringComparer.Ordinal);
        Stack<string> open = new(texts.SelectMany(WorldDeclarations).SelectMany(InterfaceNames));
        while (open.TryPop(out string? name))
        {
            if (found.Add(name))
            {
                foreach (string parent in inherited[name])
                {
                    open.Push(parent);
                }
            }
        }

        return found.Count;
    }

    private static IEnumerable<string> InterfaceNames(TypeDeclarationSyntax type) =>
        (type.BaseList?.Types ?? default)
            .Select(entry => entry.Type.DescendantNodesAndSelf().OfType<SimpleNameSyntax>().Last().Identifier.ValueText)
            .Where(name => name is ['I', _, ..] && char.IsUpper(name[1]));

    /// <summary><c>this</c> as a value where the world is composed: not the <c>this.</c> in front of a member.</summary>
    private static int CountPassedThis(string source) =>
        WorldDeclarations(source)
            .SelectMany(type => type.Members.Where(IsComposition))
            .SelectMany(member => member.DescendantNodes().OfType<ThisExpressionSyntax>())
            .Count(self => self.Parent is not MemberAccessExpressionSyntax);

    private static bool IsComposition(MemberDeclarationSyntax member) =>
        member is ConstructorDeclarationSyntax ||
        (member is MethodDeclarationSyntax method && method.Identifier.ValueText.StartsWith("Compose", StringComparison.Ordinal));

    private static Dictionary<string, int> CountSplitTypes(IEnumerable<string> sources) =>
        sources.SelectMany(source => CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .Where(type => type.Modifiers.Any(SyntaxKind.PartialKeyword))
                .Select(type => type.Identifier.ValueText)
                .Distinct(StringComparer.Ordinal))
            .GroupBy(name => name, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

    private static IEnumerable<string> SourceFiles(string relativeDirectory) =>
        Directory.EnumerateFiles(Path.Combine(RepositoryLayout.Root, relativeDirectory), "*.cs", SearchOption.AllDirectories)
            .Where(file => !RepositoryLayout.Relative(file).Contains("/obj/", StringComparison.Ordinal))
            .OrderBy(file => file, StringComparer.Ordinal);

    private static bool DeclaresPartialWorld(string source) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Any(type => type.Identifier.ValueText == "AuthoritativeWorld" && type.Modifiers.Any(SyntaxKind.PartialKeyword));

    /// <summary>The fields, properties and constructor parameters whose type names the world or the directory.</summary>
    private static List<string> FindWorldHolders(string source)
    {
        List<string> found = [];
        foreach (SyntaxNode node in CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes())
        {
            switch (node)
            {
                case FieldDeclarationSyntax field when NamesTheWorld(field.Declaration.Type):
                    found.AddRange(field.Declaration.Variables.Select(v => v.Identifier.ValueText));
                    break;
                case PropertyDeclarationSyntax property when NamesTheWorld(property.Type):
                    found.Add(property.Identifier.ValueText);
                    break;
                case ParameterSyntax { Parent.Parent: ConstructorDeclarationSyntax or TypeDeclarationSyntax, Type: { } type } parameter
                    when NamesTheWorld(type):
                    found.Add(parameter.Identifier.ValueText);
                    break;
                default:
                    break;
            }
        }

        return found;
    }

    private static bool NamesTheWorld(TypeSyntax type) =>
        type.DescendantNodesAndSelf().OfType<SimpleNameSyntax>()
            .Any(name => name.Identifier.ValueText is "AuthoritativeWorld" or "WorldDirectory" or "WorldSet");
}
