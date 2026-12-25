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
/// The Host tests run beside each other, so a class that changes state of the whole process (the packet registry, the
/// hub, the pools) belongs to the collection that runs alone (prompt 291, ADR-043).
/// </summary>
public sealed class HostCollectionGuardTests
{
    private const string Suite = "tests/server/Carbon.Host.Tests/";
    private const string Group = "PacketRegistryTestGroup.Name";

    [Fact]
    public void HostTests_ThatChangeTheProcess_AreInTheCollectionThatRunsAlone() =>
        Violations.ShouldBeEmpty(
            FindOutsiders([.. RepositoryLayout.TrackedFiles(Suite.TrimEnd('/'))
                .Where(file => file.EndsWith(".cs", StringComparison.Ordinal))
                .Where(file => File.Exists(Path.Combine(RepositoryLayout.Root, file)))
                .Select(file => (file, File.ReadAllText(Path.Combine(RepositoryLayout.Root, file))))]),
            $"configuring the packet registry or the pools, or activating a server (ADR-043), changes the whole process: put [Collection({Group})] on the class");

    [Theory]
    [InlineData("class C { void T() => PacketRegistry.Configure(pool); }")]
    [InlineData("class C { void T() => Nalix.Codec.DataFrames.PacketRegistry.Configure(null); }")]
    [InlineData("class C { void T() => ObjectPoolManager.Configure(pool); }")]
    [InlineData("class C { async Task T() => await app.ActivateAsync(token).ConfigureAwait(true); }")]
    [InlineData("class C { class Fixture { Fixture() => PacketRegistry.Configure(pool); } }")]
    [InlineData("[Collection(PasswordCostTestGroup.Name)] class C { void T() => PacketRegistry.Configure(pool); }")]
    public void CollectionRule_WhenAClassOutsideChangesTheProcess_ReportsIt(string source) =>
        FindOutsiders([("Sample.cs", source)]).Should().ContainSingle();

    [Theory]
    [InlineData("[Collection(PacketRegistryTestGroup.Name)] class C { void T() => PacketRegistry.Configure(pool); }")]
    [InlineData("class C { void T() => pool.Configure(options); } // PacketRegistry.Configure(pool)")]
    public void CollectionRule_WhenNothingOutsideChangesTheProcess_ReportsNothing(string source) =>
        FindOutsiders([("Sample.cs", source)]).Should().BeEmpty();

    [Fact]
    public void CollectionRule_WhenAnotherPartOfTheClassIsInTheCollection_ReportsNothing() =>
        FindOutsiders(
        [
            ("Sample.cs", "[Collection(PacketRegistryTestGroup.Name)] partial class C { }"),
            ("Sample.Part.cs", "partial class C { void T() => PacketRegistry.Configure(pool); }"),
        ]).Should().BeEmpty();

    // A class is in the collection when any of its parts says so; what a nested type does, its outer class does.
    private static List<string> FindOutsiders(IReadOnlyList<(string File, string Text)> sources)
    {
        List<(string File, SyntaxNode Root)> parsed =
            [.. sources.Select(source => (source.File, CSharpSyntaxTree.ParseText(source.Text).GetRoot()))];
        HashSet<string> members =
            [.. parsed.SelectMany(source => source.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                .Where(IsInGroup)
                .Select(type => type.Identifier.ValueText)];

        return [.. parsed.SelectMany(source => source.Root.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(ChangesTheProcess)
            .Select(call => call.Ancestors().OfType<TypeDeclarationSyntax>().Last().Identifier.ValueText)
            .Where(type => !members.Contains(type))
            .Distinct()
            .Select(type => $"{source.File}: {type}"))];
    }

    private static bool IsInGroup(TypeDeclarationSyntax type) =>
        type.AttributeLists.SelectMany(list => list.Attributes).Any(attribute =>
            attribute.Name.ToString() == "Collection" &&
            attribute.ArgumentList?.Arguments.Any(argument => argument.ToString() == Group) == true);

    private static bool ChangesTheProcess(InvocationExpressionSyntax call) => call.Expression switch
    {
        MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ActivateAsync" } => true,
        MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Configure" } access =>
            access.Expression.ToString().Split('.')[^1] is "PacketRegistry" or "ObjectPoolManager",
        _ => false,
    };
}
