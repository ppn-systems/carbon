// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>What changed in a bag and a purse is told by <c>BagReplicator</c> alone (prompt 199).</summary>
public sealed class BagMessageGuardTests
{
    private const string Teller = "server/Carbon.Application/World/Replication/BagReplicator.cs";

    private static readonly string[] s_messages = ["OutboundSlotChange", "OutboundWalletSync"];

    private static readonly string[] s_lists = ["SlotChanges", "WalletSyncs"];

    [Fact]
    public void BagAndPurseMessages_ShouldBeMadeByTheBagReplicatorOnly() =>
        Violations.ShouldBeEmpty(
            Directory.EnumerateFiles(Path.Combine(RepositoryLayout.Root, "server"), "*.cs", SearchOption.AllDirectories)
                .Select(file => (File: file, Name: RepositoryLayout.Relative(file)))
                .Where(file => !file.Name.Contains("/obj/", StringComparison.Ordinal) && file.Name != Teller)
                .Where(file => MakesMessage(File.ReadAllText(file.File)))
                .Select(file => file.Name),
            "tell a player of their bag and purse through BagReplicator: Stage, StageSlot or StageWallet");

    [Theory]
    [InlineData("class A { void B() => x.Add(new OutboundSlotChange(1, 2, s)); }", true)]
    [InlineData("class A { void B() => x.Add(new Messages.OutboundWalletSync(1, 2, 3, 4)); }", true)]
    [InlineData("class A { void B() => outbound.Pending.SlotChanges.Add(new(1, 2, s)); }", true)]
    [InlineData("class A { void B() => pending.WalletSyncs.Add(sync); }", true)]
    [InlineData("class A { List<OutboundSlotChange> SlotChanges { get; } = []; void B() => SlotChanges.Clear(); }", false)]
    [InlineData("class A { void B() => replicator.StageSlot(player, 1); }", false)]
    public void GuardRule_WhenASourceMakesAMessage_SeesIt(string source, bool makes) => MakesMessage(source).Should().Be(makes);

    private static bool MakesMessage(string source) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().Any(node => node switch
        {
            ObjectCreationExpressionSyntax creation =>
                creation.Type.DescendantNodesAndSelf().OfType<SimpleNameSyntax>().Any(name => s_messages.Contains(name.Identifier.ValueText)),
            InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax
                {
                    Name.Identifier.ValueText: "Add" or "AddRange",
                    Expression: MemberAccessExpressionSyntax list,
                },
            } => s_lists.Contains(list.Name.Identifier.ValueText),
            _ => false,
        });
}
