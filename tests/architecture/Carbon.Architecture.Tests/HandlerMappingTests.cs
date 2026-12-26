// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>A handler class is registered with the dispatcher once: none is left out, and a second <c>MapHandlers</c> of it is a mistake.</summary>
public sealed class HandlerMappingTests
{
    [Fact]
    public void MapHandlers_MapsEachHandlerClassOnce()
    {
        string[] mapped = [.. Mapped(LocalizationStore.ParseSources("server").Select(static s => s.Tree))];

        mapped.Should().NotBeEmpty();
        Violations.ShouldBeEmpty(Repeated(mapped), "these handler classes are mapped more than once");
    }

    [Fact]
    public void MapHandlers_MapsEveryHandlerClass()
    {
        SyntaxTree[] trees = [.. LocalizationStore.ParseSources("server").Select(static s => s.Tree)];
        string[] handlers = [.. Handlers(trees)];

        handlers.Should().NotBeEmpty();
        Violations.ShouldBeEmpty(
            handlers.Except(Mapped(trees), StringComparer.Ordinal), "a handler class nobody maps leaves its opcodes unanswered");
    }

    [Fact]
    public void Repeated_FindsAHandlerClassMappedTwice()
    {
        SyntaxTree tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(
            "class C { void M() { b.MapHandlers(() => new MailHandlers()).MapHandlers(() => new ItemHandlers()); b.MapHandlers(() => new MailHandlers()); } }");

        Repeated(Mapped([tree])).Should().Equal("MailHandlers");
    }

    private static IEnumerable<string> Repeated(IEnumerable<string> names) =>
        names.GroupBy(static n => n).Where(static g => g.Count() > 1).Select(static g => g.Key);

    private static IEnumerable<string> Handlers(IEnumerable<SyntaxTree> trees) =>
        trees
            .SelectMany(static t => t.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            .Where(static c => c.AttributeLists.SelectMany(static l => l.Attributes).Any(static a => a.Name.ToString() == "PacketHandler"))
            .Select(static c => c.Identifier.ValueText);

    private static IEnumerable<string> Mapped(IEnumerable<SyntaxTree> trees) =>
        trees
            .SelectMany(static t => t.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            .Where(static i => i.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "MapHandlers" })
            .SelectMany(static i => i.ArgumentList.Arguments)
            .Select(static a => a.Expression)
            .OfType<LambdaExpressionSyntax>()
            .Select(static l => l.Body)
            .OfType<ObjectCreationExpressionSyntax>()
            .Select(static c => c.Type.ToString());
}
