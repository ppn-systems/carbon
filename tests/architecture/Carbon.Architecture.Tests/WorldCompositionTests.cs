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
/// ADR-111: a world feature is a class of its own. The list of partial files of <c>AuthoritativeWorld</c> may only
/// shrink (D8), and a class in a feature folder never holds the world or the world directory (D3).
/// </summary>
public sealed class WorldCompositionTests
{
    private const string WorldFolder = "server/Carbon.Application/World";

    /// <summary>Remove a name when its file goes. A new feature is a class in its folder, not a new name here.</summary>
    private static readonly string[] s_partialFiles =
    [
        "AuthoritativeWorld.cs",
        "AuthoritativeWorld.Achievements.cs",
        "AuthoritativeWorld.AdminCommands.cs",
        "AuthoritativeWorld.Auction.cs",
        "AuthoritativeWorld.Boats.cs",
        "AuthoritativeWorld.Chat.cs",
        "AuthoritativeWorld.CombatAndSkills.cs",
        "AuthoritativeWorld.Cosiness.cs",
        "AuthoritativeWorld.Creative.cs",
        "AuthoritativeWorld.Creatures.cs",
        "AuthoritativeWorld.Death.cs",
        "AuthoritativeWorld.Defence.cs",
        "AuthoritativeWorld.Duels.cs",
        "AuthoritativeWorld.Economy.cs",
        "AuthoritativeWorld.EnchantMending.cs",
        "AuthoritativeWorld.Enchanting.cs",
        "AuthoritativeWorld.Farming.cs",
        "AuthoritativeWorld.Features.cs",
        "AuthoritativeWorld.GuildVault.cs",
        "AuthoritativeWorld.GuildWar.cs",
        "AuthoritativeWorld.InventoryAndLoot.cs",
        "AuthoritativeWorld.Mail.cs",
        "AuthoritativeWorld.Mounts.cs",
        "AuthoritativeWorld.Parties.cs",
        "AuthoritativeWorld.Pets.cs",
        "AuthoritativeWorld.PropRegrowth.cs",
        "AuthoritativeWorld.Quests.cs",
        "AuthoritativeWorld.Sockets.cs",
        "AuthoritativeWorld.StatusEffects.cs",
        "AuthoritativeWorld.Survival.cs",
        "AuthoritativeWorld.TickAndAoi.cs",
        "AuthoritativeWorld.Water.cs",
        "AuthoritativeWorld.WorldBoss.cs",
        "AuthoritativeWorld.WorldPropsAndBuilding.cs",
    ];

    /// <summary>
    /// The router moves a player between worlds, so it looks worlds up. It is not a feature of one world.
    /// May only shrink.
    /// </summary>
    private static readonly string[] s_worldHolders = [WorldFolder + "/FastTravel/WorldFastTravelRouter.cs"];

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
    public void FeatureFolders_ShouldNotHoldTheWorld()
    {
        Violations.ShouldBeEmpty(
            SourceFiles(WorldFolder)
                .Select(RepositoryLayout.Relative)
                .Where(file => file[(WorldFolder.Length + 1)..].Contains('/', StringComparison.Ordinal) && !s_worldHolders.Contains(file))
                .SelectMany(file => FindWorldHolders(File.ReadAllText(Path.Combine(RepositoryLayout.Root, file))).Select(name => $"{file}: {name}")),
            "take the services you need, or a narrow interface from World/Hosting (ADR-111 D3)");
    }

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
            .Any(name => name.Identifier.ValueText is "AuthoritativeWorld" or "WorldDirectory");
}
