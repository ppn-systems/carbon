// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Hud.Economy.Trade;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Maps.Settlements;
using Carbon.Progression.Actors;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client shows of the wandering trader (ADR-089).</summary>
[Collection("GameText")]
public sealed class WanderingTraderClientTests
{
    [Theory]
    [InlineData(SystemNoticeKind.WanderingTraderArrived)]
    [InlineData(SystemNoticeKind.WanderingTraderLeaving)]
    public void Notice_NamesTheVillageTiles(SystemNoticeKind kind)
    {
        ChatLine line = new() { Channel = ChatChannel.System, NoticeKind = kind, Args = ["120", "-45"] };

        ChatLineFormatter.FormatNotice(line).Should().Contain("120").And.Contain("-45");
    }

    [Theory]
    [InlineData("5", "in 5 min")]
    [InlineData("1", "in 1 min")]
    [InlineData("0", "in less than a minute")]
    public void LeavingNotice_TellsTheTimeThatIsLeft(string minutes, string said)
    {
        ChatLine line = new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.WanderingTraderLeaving, Args = ["120", "-45", minutes] };

        ChatLineFormatter.FormatNotice(line).Should().Contain(said);
    }

    [Fact]
    public void Minimap_GivesTheWandererItsOwnIcon()
    {
        RemoteEntityView wanderer = new(1UL, EntityKind.Npc, string.Empty, Vector2.Zero, Vector2.Zero, 8f, 10f, 10f, ArchetypeId: WanderingTraderNpc.ArchetypeId);

        MinimapIconCollector.Classify(in wanderer, new Traders()).Should().Be(MinimapIconKind.WanderingTrader);
    }

    [Fact]
    public void TradeWindow_HasNoSellSideForTheWanderer()
    {
        TraderView wanderer = new(1UL, TraderKind.None, 0L, DateTimeOffset.UnixEpoch, [], [], CanRepair: false);

        TradeWindowRules.BuysFromPlayers(wanderer).Should().BeFalse();
        TradeWindowRules.BuysFromPlayers(wanderer with { Kind = TraderKind.Merchant }).Should().BeTrue();
    }

    private sealed class Traders : INpcCapabilityLookup
    {
        public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => NpcCapabilities.Trader;
    }
}
