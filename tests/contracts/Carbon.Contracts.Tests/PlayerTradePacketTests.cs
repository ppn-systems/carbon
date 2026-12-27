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
    public void ClientPackets_CarryNoPricesOrOutcomes_AndRoundTrip()
    {
        // The client names slots, items and counts; the server decides everything else.
        Assert.Equal(["SessionId", "Gold", "Items"], Fields<SetPlayerTradeOffer>());
        Assert.Equal(["SessionId", "Revision"], Fields<LockPlayerTrade>());
        Assert.Equal(["SessionId"], Fields<UnlockPlayerTrade>());
        Assert.Equal(["SessionId", "Revision"], Fields<ConfirmPlayerTrade>());
        Assert.Equal(["SessionId"], Fields<CancelPlayerTrade>());

        using SetPlayerTradeOffer offer = new() { SessionId = 4, Gold = 250, Items = [new BagItemWire { Slot = 1, ItemId = 3, Quantity = 1 }, new BagItemWire { Slot = 9, ItemId = 4, Quantity = 40 }] };
        using SetPlayerTradeOffer offerCopy = SetPlayerTradeOffer.Deserialize(offer.Serialize());
        Assert.Equal((uint)4, offerCopy.SessionId);
        Assert.Equal(250L, offerCopy.Gold);
        Assert.Equal([(1, 3, 1), (9, 4, 40)], offerCopy.Items.Select(static i => ((int)i.Slot, (int)i.ItemId, (int)i.Quantity)));

        using ConfirmPlayerTrade confirm = new() { SessionId = 4, Revision = 7 };
        using ConfirmPlayerTrade confirmCopy = ConfirmPlayerTrade.Deserialize(confirm.Serialize());
        Assert.Equal(((uint)4, (uint)7), (confirmCopy.SessionId, confirmCopy.Revision));

        using AnswerPlayerTrade respond = new() { RequesterNetworkId = 99, Accept = true };
        using AnswerPlayerTrade respondCopy = AnswerPlayerTrade.Deserialize(respond.Serialize());
        Assert.True(respondCopy.Accept);
        Assert.Equal(99UL, respondCopy.RequesterNetworkId);
    }

    [Fact]
    public void Status_RoundTrips_WithTheFullItemOfEachLine()
    {
        using PlayerTradeChangedEvent status = new()
        {
            SessionId = 2,
            Phase = PlayerTradePhase.Locked,
            Result = PlayerTradeResult.None,
            PartnerNetworkId = 5,
            PartnerName = "Bob",
            Revision = 3,
            ConfirmCountdownMs = 3000,
            Consent = TradeConsent.MyLocked | TradeConsent.TheirLocked,
            MyGold = 10,
            TheirGold = 20,
            MyLines =
            [
                new()
                {
                    BagSlot = 0,
                    Stack = new() { ItemId = 3, Quantity = 1, Durability = 55.5f, UpgradeLevel = 8, EnchantLines = 0xABCDUL, EnchantCount = 3 },
                },
            ],
            TheirLines = [new() { BagSlot = 4, Stack = new() { ItemId = 4, Quantity = 12 } }],
        };
        using PlayerTradeChangedEvent copy = PlayerTradeChangedEvent.Deserialize(status.Serialize());
        Assert.Equal("Bob", copy.PartnerName);
        Assert.Equal(PlayerTradePhase.Locked, copy.Phase);
        Assert.Equal((ushort)3000, copy.ConfirmCountdownMs);
        Assert.Equal(TradeConsent.MyLocked | TradeConsent.TheirLocked, copy.Consent);
        Assert.Equal(status.MyLines, copy.MyLines);
        Assert.Equal(status.TheirLines, copy.TheirLines);

        using PlayerTradeInvitedEvent invite = new() { RequesterNetworkId = 8, RequesterName = "Alice", ExpiresInSeconds = 20 };
        using PlayerTradeInvitedEvent inviteCopy = PlayerTradeInvitedEvent.Deserialize(invite.Serialize());
        Assert.Equal("Alice", inviteCopy.RequesterName);
        Assert.Equal((byte)20, inviteCopy.ExpiresInSeconds);
    }

    private static string[] Fields<T>() => [.. typeof(T)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Where(static p => p.GetCustomAttribute<SerializeOrderAttribute>() is not null)
        .OrderBy(static p => p.GetCustomAttribute<SerializeOrderAttribute>()!.Order)
        .Select(static p => p.Name)];
}
