// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Carbon.Testing;
using Nalix.Abstractions.Serialization;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>
/// ADR-191 D5: a name says which way a packet goes. A client packet is a verb with its object, a server packet ends in
/// <c>Reply</c> (it answers one request and is never pushed) or <c>Event</c> (everything else), a row ends in
/// <c>Wire</c>, and the opcode constant, the packet and its file have one name.
/// </summary>
public sealed class ContractNameTests
{
    /// <summary>
    /// The client packets that carry an action and keep their names until part 5 of prompt 353 splits them into one
    /// packet per verb (ADR-191 D8). This list only shrinks.
    /// </summary>
    private static readonly string[] s_splitByVerbLater =
    [
        "AchievementCommand", "AuctionCommand", "BountyBoardAction", "CreativeSpawnItem", "DuelCommand",
        "EnchantItemRequest", "FarmAction", "FriendCommand", "GuildCommand", "GuildVaultCommand", "GuildWarCommand",
        "MailCommand", "PartyCommand", "PetCommand", "PlayerTradeCommand", "QuestCommand", "RiftCommand",
        "SkillTrainingRequest", "SocketItemRequest", "TowerCommand", "TreasureDig", "WaystoneCommand",
    ];

    /// <summary>
    /// The one reply outside the number of its request: ADR-191 D2 put it in the upper half, and a number is not given
    /// twice.
    /// </summary>
    private const string ReplyInTheUpperHalf = "IssueRememberTokenReply";

    private static readonly string[] s_notTheEndOfAClientName = ["Request", "Command", "Reply", "Event"];

    [Fact]
    public void ClientPackets_ShouldNotBeNamedAsAnEnvelopeOrAnAnswer()
    {
        string[] wrong =
        [
            .. ContractAssemblies.Packets
                .Where(IsFromTheClient)
                .Select(static t => t.Name)
                .Where(static name => !s_splitByVerbLater.Contains(name) && !IsClientName(name)),
        ];
        Assert.Empty(wrong);
    }

    [Fact]
    public void SplitByVerbLater_ShouldNameOnlyClientPacketsThatStillExist()
    {
        Assert.Subset(
            ContractAssemblies.Packets.Where(IsFromTheClient).Select(static t => t.Name).ToHashSet(StringComparer.Ordinal),
            s_splitByVerbLater.ToHashSet(StringComparer.Ordinal));
    }

    [Fact]
    public void ServerPackets_ShouldBeRepliesAtTheNumberOfTheirRequest_AndEventsInTheUpperHalf()
    {
        Assert.Empty(ContractAssemblies.Packets
            .Where(static t => !IsFromTheClient(t))
            .Where(static t => !IsServerName(t.Name, ContractAssemblies.OpCodeOf(t)))
            .Select(static t => t.Name));
    }

    [Fact]
    public void OpCodeConstants_ShouldBeNamedAfterTheirPackets()
    {
        Dictionary<ushort, string> constants = ContractAssemblies.OpCodeClasses
            .SelectMany(static t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .ToDictionary(static f => (ushort)f.GetRawConstantValue()!, static f => f.Name);

        Assert.Empty(ContractAssemblies.Packets
            .Where(t => constants.GetValueOrDefault(ContractAssemblies.OpCodeOf(t)) != t.Name)
            .Select(static t => t.Name));
    }

    [Fact]
    public void Packets_ShouldStandInAFileOfTheirName()
    {
        string contracts = Path.Combine(RepositoryPaths.Root, "contracts");
        HashSet<string> files = new(
            Directory.EnumerateFiles(contracts, "*.cs", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(contracts, file).Replace(Path.DirectorySeparatorChar, '.')),
            StringComparer.Ordinal);

        Assert.Empty(ContractAssemblies.Packets
            .Where(t => !files.Contains(t.FullName + ".cs"))
            .Select(static t => t.FullName!));
    }

    [Fact]
    public void Rows_ShouldEndInWire()
    {
        Assert.Empty(ContractAssemblies.Types
            .Where(static t => t.GetCustomAttribute<SerializePackableAttribute>() is not null)
            .Except(ContractAssemblies.Packets)
            .Where(static t => !t.IsEnum && !t.Name.EndsWith("Wire", StringComparison.Ordinal))
            .Select(static t => t.FullName!));
    }

    [Theory]
    [InlineData("OpenChest", true)]
    [InlineData("RequestPlayerTrade", true)]
    [InlineData("ChestOpenRequest", false)]
    [InlineData("MailCommand", false)]
    [InlineData("ProfileStatusReply", false)]
    [InlineData("CombatHitEvent", false)]
    public void ClientNameRule_ShouldRefuseAnEnvelopeOrAnAnswer(string name, bool allowed) =>
        Assert.Equal(allowed, IsClientName(name));

    [Theory]
    [InlineData("ListMailReply", 0x5121, true)]
    [InlineData("CombatHitEvent", 0x4840, true)]
    [InlineData("IssueRememberTokenReply", 0x2820, true)]
    [InlineData("MailPage", 0x5121, false)]
    [InlineData("ListMailReply", 0x5920, false)]
    [InlineData("CombatHitEvent", 0x4041, false)]
    public void ServerNameRule_ShouldTieTheEndingToTheNumber(string name, int opCode, bool allowed)
    {
        ArgumentNullException.ThrowIfNull(name);
        Assert.Equal(allowed, IsServerName(name, (ushort)opCode));
    }

    private static bool IsFromTheClient(Type packet) => packet.Namespace!.EndsWith(".C2S", StringComparison.Ordinal);

    private static bool IsClientName(string name) =>
        !s_notTheEndOfAClientName.Any(end => name.EndsWith(end, StringComparison.Ordinal));

    private static bool IsServerName(string name, ushort opCode)
    {
        // The upper half of a band: band + 0x800, and band + 0x80 for the 0x100 numbers of Common (ADR-191 D2).
        bool upper = opCode < 0x1000 ? (opCode & 0x80) != 0 : (opCode & 0x800) != 0;
        return name.EndsWith("Reply", StringComparison.Ordinal) ? !upper || name == ReplyInTheUpperHalf
            : name.EndsWith("Event", StringComparison.Ordinal) && upper;
    }
}
