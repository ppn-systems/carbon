// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Reflection;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Exchange.C2S;
using Carbon.Contracts.Items.Exchange.S2C;
using Nalix.Abstractions.Serialization;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of player-to-player trade (ADR-059).</summary>
public sealed class PlayerTradePacketTests
{
    [Fact]
    public void WireProtocol_Version_IsAtLeastOne() => Assert.True(WireProtocol.Version >= 1); // ADR-073: v1 baseline

    [Fact]
    public void Opcodes_SitInTheTradeBand_AndAreDistinct()
    {
        ushort[] codes =
        [
            ItemOpCode.PlayerTradeRequest, ItemOpCode.PlayerTradeRespond, ItemOpCode.PlayerTradeOffer,
            ItemOpCode.PlayerTradeCommand, ItemOpCode.PlayerTradeInvite, ItemOpCode.PlayerTradeStatus,
        ];
        Assert.All(codes, static c => Assert.InRange(c, (ushort)0x40C0, (ushort)0x40CF));
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void ClientPackets_CarryNoPricesOrOutcomes_AndRoundTrip()
    {
        // The client names slots, items and counts; the server decides everything else.
        Assert.Equal(["SessionId", "Gold", "BagSlots", "ItemIds", "Quantities"], Fields<PlayerTradeOffer>());
        Assert.Equal(["SessionId", "Action", "Revision"], Fields<PlayerTradeCommand>());

        using PlayerTradeOffer offer = new() { SessionId = 4, Gold = 250, BagSlots = [1, 9], ItemIds = [3, 4], Quantities = [1, 40] };
        using PlayerTradeOffer offerCopy = PlayerTradeOffer.Deserialize(offer.Serialize());
        Assert.Equal((uint)4, offerCopy.SessionId);
        Assert.Equal(250L, offerCopy.Gold);
        Assert.Equal(new ushort[] { 1, 9 }, offerCopy.BagSlots);
        Assert.Equal(new ushort[] { 40 }, offerCopy.Quantities[1..]);

        using PlayerTradeCommand command = new() { SessionId = 4, Action = PlayerTradeAction.Confirm, Revision = 7 };
        using PlayerTradeCommand commandCopy = PlayerTradeCommand.Deserialize(command.Serialize());
        Assert.Equal(PlayerTradeAction.Confirm, commandCopy.Action);
        Assert.Equal((uint)7, commandCopy.Revision);

        using PlayerTradeRespond respond = new() { RequesterNetworkId = 99, Accept = true };
        using PlayerTradeRespond respondCopy = PlayerTradeRespond.Deserialize(respond.Serialize());
        Assert.True(respondCopy.Accept);
        Assert.Equal(99UL, respondCopy.RequesterNetworkId);
    }

    [Fact]
    public void Status_RoundTrips_WithTheFullItemOfEachLine()
    {
        using PlayerTradeStatus status = new()
        {
            SessionId = 2,
            Phase = PlayerTradePhase.Locked,
            Result = PlayerTradeResult.None,
            PartnerNetworkId = 5,
            PartnerName = "Bob",
            Revision = 3,
            ConfirmCountdownMs = 3000,
            TradeFlags = PlayerTradeStatus.FlagMyLocked | PlayerTradeStatus.FlagTheirLocked,
            MyGold = 10,
            TheirGold = 20,
            MyLineCount = 1,
            BagSlots = [0, 4],
            ItemIds = [3, 4],
            Quantities = [1, 12],
            Durabilities = [55.5f, 0f],
            UpgradeLevels = [8, 0],
            EnchantLines = [0xABCDUL, 0UL],
            EnchantCounts = [3, 0],
        };
        using PlayerTradeStatus copy = PlayerTradeStatus.Deserialize(status.Serialize());
        Assert.Equal("Bob", copy.PartnerName);
        Assert.Equal(PlayerTradePhase.Locked, copy.Phase);
        Assert.Equal((ushort)3000, copy.ConfirmCountdownMs);
        Assert.Equal((byte)8, copy.UpgradeLevels[0]);
        Assert.Equal(0xABCDUL, copy.EnchantLines[0]);
        Assert.Equal((byte)3, copy.EnchantCounts[0]);
        Assert.Equal(55.5f, copy.Durabilities[0]);
        Assert.Equal((ushort)12, copy.Quantities[1]);

        using PlayerTradeInvite invite = new() { RequesterNetworkId = 8, RequesterName = "Alice", ExpiresInSeconds = 20 };
        using PlayerTradeInvite inviteCopy = PlayerTradeInvite.Deserialize(invite.Serialize());
        Assert.Equal("Alice", inviteCopy.RequesterName);
        Assert.Equal((byte)20, inviteCopy.ExpiresInSeconds);
    }

    private static string[] Fields<T>() => [.. typeof(T)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Where(static p => p.GetCustomAttribute<SerializeOrderAttribute>() is not null)
        .OrderBy(static p => p.GetCustomAttribute<SerializeOrderAttribute>()!.Order)
        .Select(static p => p.Name)];
}
