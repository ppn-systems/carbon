// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// A request sent without a waiter has no reply to carry a refusal by the rate limit or by the packet's bounds: the
/// client learns of it from a directive, and says it only for a request listed in <c>OneWayRequests</c>. So every such
/// request is listed there, or is named here with the reason it stays silent.
/// </summary>
public sealed class OneWayRequestGuardTests
{
    private const string Client = "app/Carbon.App.Networking";

    private static readonly string[] s_unanswered =
    [
        // Input, not an action to answer: sent many times a second.
        "MoveCharacter",
        "PerformAttack",

        // A mark on the map, seen when the server takes it; it has never said a refusal.
        "PingParty",
    ];

    [Fact]
    public void EveryRequestSentWithoutAWaiter_IsListedOrExcepted()
    {
        HashSet<string> requests = LocalizationStore.ParseSources("contracts")
            .Where(static s => s.Path.Replace('\\', '/').Contains("/C2S/", StringComparison.Ordinal))
            .SelectMany(static s => s.Tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            .Select(static c => c.Identifier.ValueText)
            .ToHashSet(StringComparer.Ordinal);
        List<(string Path, SyntaxNode Root)> sources = [.. LocalizationStore.ParseSources(Client)
            .Select(static s => (s.Path.Replace('\\', '/'), s.Tree.GetRoot()))];
        HashSet<string> listed = sources
            .Single(static s => s.Path.EndsWith("/OneWayRequests.cs", StringComparison.Ordinal))
            .Root.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
            .Where(static access => access.Name.Identifier.ValueText == "StaticOpCode")
            .Select(static access => access.Expression.ToString())
            .ToHashSet(StringComparer.Ordinal);

        HashSet<string> sent = new(StringComparer.Ordinal);
        foreach ((_, SyntaxNode root) in sources)
        {
            HashSet<string> waiting = WaitingMethods(root);
            foreach (InvocationExpressionSyntax call in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (Leased(call) is { } leased)
                {
                    // A lease goes out without a waiter unless the method that takes it awaits the reply.
                    if (call.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault() is { } method &&
                        !waiting.Contains(method.Identifier.ValueText))
                    {
                        _ = sent.Add(leased);
                    }
                }
                else if (GenericName(call) is { TypeArgumentList.Arguments: [IdentifierNameSyntax type] } generic &&
                    (call.Expression.ToString().StartsWith("PacketOutbox.", StringComparison.Ordinal) ||
                        (!waiting.Contains(generic.Identifier.ValueText) && !Waits(call.ArgumentList, waiting))))
                {
                    // PacketOutbox only sends; another generic method waits if the one of that name in this file does.
                    _ = sent.Add(type.Identifier.ValueText);
                }
            }
        }

        // A type parameter or a reply type is not a request.
        sent.IntersectWith(requests);
        sent.Should().Contain("InviteToParty", "the scan finds what the client sends");

        Violations.ShouldBeEmpty(
            sent.Except(listed).Except(s_unanswered),
            "add the request to OneWayRequests so a refusal is said, or await its reply and say the refusal");
        Violations.ShouldBeEmpty(
            s_unanswered.Where(name => !sent.Contains(name) || listed.Contains(name)),
            "remove the exception: the request is listed or is no longer sent without a waiter");
    }

    // The methods of a file that await a reply, directly or through another method of the file.
    private static HashSet<string> WaitingMethods(SyntaxNode root)
    {
        MethodDeclarationSyntax[] methods = [.. root.DescendantNodes().OfType<MethodDeclarationSyntax>()];
        HashSet<string> waiting = new(StringComparer.Ordinal);
        bool grew = true;
        while (grew)
        {
            grew = false;
            foreach (MethodDeclarationSyntax method in methods)
            {
                bool waits = Waits(method, waiting);
                grew |= waits && waiting.Add(method.Identifier.ValueText);
            }
        }

        return waiting;
    }

    private static bool Waits(SyntaxNode node, HashSet<string> waiting) =>
        node.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(call =>
            GenericName(call)?.Identifier.ValueText is "RequestAsync" or "StreamAnsweredAsync" ||
            call.Expression.ToString().StartsWith("MutationRequests.SendAsync", StringComparison.Ordinal) ||
            (OwnMethod(call) is { } own && waiting.Contains(own)));

    // The name of a method called on this class, generic or not.
    private static string? OwnMethod(InvocationExpressionSyntax call) => call.Expression switch
    {
        SimpleNameSyntax name => name.Identifier.ValueText,
        MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access => access.Name.Identifier.ValueText,
        _ => null,
    };

    // PacketFactory<TPacket>.Acquire() puts the type on the receiver, not on the method.
    private static string? Leased(InvocationExpressionSyntax call) => call.Expression is MemberAccessExpressionSyntax
    {
        Name.Identifier.ValueText: "Acquire",
        Expression: GenericNameSyntax { Identifier.ValueText: "PacketFactory", TypeArgumentList.Arguments: [IdentifierNameSyntax type] },
    } ? type.Identifier.ValueText : null;

    private static GenericNameSyntax? GenericName(InvocationExpressionSyntax call) => call.Expression switch
    {
        GenericNameSyntax generic => generic,
        MemberAccessExpressionSyntax { Name: GenericNameSyntax generic } => generic,
        _ => null,
    };
}
