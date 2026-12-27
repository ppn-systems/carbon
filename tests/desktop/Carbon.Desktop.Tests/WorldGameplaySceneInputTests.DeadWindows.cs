// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Items.Exchange;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Hud;
using Carbon.Items.Containers;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The dead hold no window: what the server holds open is let go while the death screen stands.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    public enum ServerWindow
    {
        Chest,
        Furnace,
        GuildVault,
        Trader,
        Auction,
        Mail,
    }

    [Theory]
    [InlineData(ServerWindow.Chest)]
    [InlineData(ServerWindow.Furnace)]
    [InlineData(ServerWindow.GuildVault)]
    [InlineData(ServerWindow.Trader)]
    [InlineData(ServerWindow.Auction)]
    [InlineData(ServerWindow.Mail)]
    public void DeathScreen_WithAServerWindowOpen_ClosesItsViewOnceInTenFrames(ServerWindow window)
    {
        (Action open, Action closedOnce) = this.ServeView(window);
        open();

        this.Die();
        for (int frame = 0; frame < 10; frame++)
        {
            this.Frame();
        }

        closedOnce();
    }

    [Theory]
    [InlineData(ServerWindow.Chest)]
    [InlineData(ServerWindow.Furnace)]
    [InlineData(ServerWindow.GuildVault)]
    [InlineData(ServerWindow.Trader)]
    [InlineData(ServerWindow.Auction)]
    [InlineData(ServerWindow.Mail)]
    public void DeathScreen_AViewThatArrivesWhileDead_IsClosed(ServerWindow window)
    {
        this.Die();
        this.Frame();

        (_, Action closedOnce) = this.ServeView(window);
        this.Frame();
        this.Frame();

        closedOnce();
    }

    [Fact]
    public void DeathScreen_WithATradeBetweenTwo_CancelsItOnceWhileTheServerIsSilent()
    {
        IPlayerTradeSession trade = Substitute.For<IPlayerTradeSession>();
        _session.PlayerTrade.Returns(trade);
        PlayerTradeView open = TradeOf(1U);
        trade.Active.Returns(open);
        trade.TrySend(default!, default).ReturnsForAnyArgs(true);
        _scene.HudRenderer!.PlayerTradeWindow.Show(open);

        this.Die();
        for (int frame = 0; frame < 10; frame++)
        {
            this.Frame();
        }

        trade.Received(1).TrySend(open, PlayerTradeAction.Cancel);

        // The next one, asked for while the hero lies there, is cancelled as well.
        PlayerTradeView next = TradeOf(2U);
        trade.Active.Returns(next);
        this.Frame();
        this.Frame();

        trade.Received(1).TrySend(next, PlayerTradeAction.Cancel);
    }

    private static PlayerTradeView TradeOf(uint id) => new(
        id, PlayerTradePhase.Open, 2UL, "Ann", 1U, DateTimeOffset.UnixEpoch, false, false, false, false, 0L, 0L, [], []);

    private void Die() => _session.Death.View.Returns(new DeathView(DeathCause.Drowning, 0));

    // The server holds a view of the window open until it is closed; returns how to show it and how to check the close.
    private (Action Open, Action ClosedOnce) ServeView(ServerWindow window)
    {
        HudOverlayRenderer hud = _scene.HudRenderer!;
        bool closed = false;
        switch (window)
        {
            case ServerWindow.Chest:
                ChestView chest = new(0, 0, 27, new ItemSlot[27]);
                _session.Storage.Active.Returns(_ => closed ? null : chest);
                _session.Storage.When(static s => s.Close()).Do(_ => closed = true);
                return (() => hud.ChestWindow.Show(chest), () => _session.Storage.Received(1).Close());
            case ServerWindow.Furnace:
                FurnaceView furnace = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0f, 0f, false, DateTimeOffset.UnixEpoch);
                _session.Smelting.Active.Returns(_ => closed ? null : furnace);
                _session.Smelting.When(static s => s.Close()).Do(_ => closed = true);
                return (() => hud.FurnaceWindow.Show(furnace), () => _session.Smelting.Received(1).Close());
            case ServerWindow.GuildVault:
                ISocialSession social = Substitute.For<ISocialSession>();
                _fake.Social = social;
                GuildVaultContents vault = new(2, 27, 10_000L, 10_000L, 35_000L, 5, new ItemSlot[54], []);
                social.Vault.Active.Returns(_ => closed ? null : vault);
                social.Vault.When(static v => v.Close()).Do(_ => closed = true);
                return (() => hud.GuildVaultWindow.Show(vault), () => social.Vault.Received(1).Close());
            case ServerWindow.Trader:
                TraderView trader = TraderViews.Of(5UL, default, 0L, DateTimeOffset.UnixEpoch, [], [], [], [], [], false, false);
                _session.Trading.ActiveTrader.Returns(_ => closed ? null : trader);
                _session.Trading.When(static t => t.Close()).Do(_ => closed = true);
                return (() => hud.TradeWindow.Show(trader), () => _session.Trading.Received(1).Close());
            case ServerWindow.Auction:
                AuctionContents auction = new(new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []);
                _session.Auction.Active.Returns(_ => closed ? null : auction);
                _session.Auction.When(static a => a.Close()).Do(_ => closed = true);
                return (() => hud.AuctionWindow.Show(auction), () => _session.Auction.Received(1).Close());
            case ServerWindow.Mail:
            default:
                MailContents mail = new(0, 0, [], 20L, 30L, 2, 100_000L);
                _session.Mail.Active.Returns(_ => closed ? null : mail);
                _session.Mail.When(static m => m.Close()).Do(_ => closed = true);
                return (() => hud.MailWindow.Show(mail), () => _session.Mail.Received(1).Close());
        }
    }
}
