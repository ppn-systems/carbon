// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Social.Parties;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Achievements;
using Carbon.Progression.Actors;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using static Carbon.Desktop.Tests.ForgeWindowPlaces;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A window stays open while the player changes world and character: what it draws is what a window built over the new
/// state draws, and what it sends is about the new state (prompt 424). The features of a session keep their object; what
/// they answer changes, and the world's chunks are another object.
/// </summary>
[Collection("GameText")]
public sealed class WindowWorldChangeTests : IDisposable
{
    private const int ScreenWidth = 1280;
    private const int ScreenHeight = 720;

    // Where "kill_1000", the achievement only the second character earned, stands among the combat achievements.
    private const int TitledRowOfTheSecond = 2;

    private static readonly TimeSpan s_restockIn = TimeSpan.FromMinutes(1);

    private readonly ILocalizer _previous = GameText.Current;

    public WindowWorldChangeTests() => GameText.Current = new KeyLocalizer();

    public void Dispose() => GameText.Current = _previous;

    /// <summary>Which of the two worlds and characters the stand-in answers for.</summary>
    private enum Side
    {
        First,
        Second,
    }

    [Fact]
    public void TheBag_DrawsAndMovesWhatTheNewCharacterHolds()
    {
        using WindowRecordStage stage = new();
        Change(
            stage,
                        static s => s.Hud.PlayerWindow, static s => _ = s.Hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Inventory));

        PlayerModalLayout layout = InventoryModalLayout.Compute(ScreenWidth, ScreenHeight, showCreativeCatalog: false);
        RectangleF slot = InventoryModalLayout.GetSlotRect(in layout, BagSlotOf(Side.Second));
        Click(stage.Hud.PlayerWindow, slot, HudMouseButton.Right);

        _ = stage.World.Inner.Bag.Received(1).TryQuickMoveInventorySlot((ushort)BagSlotOf(Side.Second));
    }

    [Fact]
    public void TheChest_DrawsAndTakesFromTheNewChest()
    {
        using WindowRecordStage stage = new();
        Change(
            stage,
                        static s => s.Hud.ChestWindow, static s => s.Hud.ChestWindow.Sync(0.1f),
            after: static s => s.Hud.ChestWindow.Sync(0.1f));

        Click(stage.Hud.ChestWindow, ChestLayout.For(ScreenWidth, ScreenHeight, 27).SlotRect(1), HudMouseButton.Right);

        _ = stage.World.Inner.Storage.Received(1).TryTake(1, ushort.MaxValue, 1, 2);
    }

    [Fact]
    public void TheAuction_DrawsAndBuysTheNewListing()
    {
        ManualClock clock = new();
        using WindowRecordStage stage = new(clock);
        Change(
            stage,
                        static s => s.Hud.AuctionWindow, static s => s.Hud.AuctionWindow.Sync(0.1f),
            after: static s => s.Hud.AuctionWindow.Sync(0.1f));

        AuctionLayout layout = AuctionLayout.For(ScreenWidth, ScreenHeight);
        for (int press = 0; press < 2; press++)
        {
            clock.Advance(TimeSpan.FromSeconds(0.5));
            Click(stage.Hud.AuctionWindow, layout.PaneButton);
        }

        _ = stage.World.Inner.Auction.Received(1).TryBuy(21UL, 90L);
    }

    [Fact]
    public void ThePlayerTrade_DrawsAndCancelsTheNewTrade()
    {
        using WindowRecordStage stage = new();
        Change(
            stage,
                        static s => s.Hud.PlayerTradeWindow, static s => s.Hud.PlayerTradeWindow.Sync(0.1f),
            after: static s => s.Hud.PlayerTradeWindow.Sync(0.1f));

        stage.Hud.State.Windows.Close(stage.Hud.PlayerTradeWindow);
        stage.Hud.PlayerTradeWindow.Sync(0.1f);

        _ = stage.World.Inner.PlayerTrade.Received(1).TryCancel(Arg.Is<PlayerTradeView>(static t => t.PartnerName == "Bich"));
    }

    [Fact]
    public void TheTrader_DrawsAndRestocksTheNewOne()
    {
        ManualClock clock = new();
        using WindowRecordStage stage = new(clock);
        Change(
            stage,
                        static s => s.Hud.TradeWindow, static s => s.Hud.TradeWindow.Sync(0.1f),
            after: static s => s.Hud.TradeWindow.Sync(0.1f));

        clock.Advance(s_restockIn + TimeSpan.FromSeconds(1));
        stage.Hud.TradeWindow.Sync(0.1f);

        stage.World.Inner.Trading.ReceivedCalls()
            .Where(static call => call.GetMethodInfo().Name == nameof(ITraderSession.TryOpen))
            .Select(static call => (ulong)call.GetArguments()[0]!)
            .Should().Equal(TraderOf(Side.Second));
    }

    [Fact]
    public void TheCodex_DrawsAndShowsTheTitleTheNewCharacterEarned()
    {
        using WindowRecordStage stage = new();
        Change(
            stage,
                        static s => s.Hud.CodexWindow,
            static s =>
            {
                s.Hud.CodexWindow.Open();
                s.Hud.CodexWindow.State.ActiveTab = CodexModalTab.Achievements;
            });

        CodexAchievementsLayout layout = new(CodexModalLayout.Compute(ScreenWidth, ScreenHeight));
        Click(stage.Hud.CodexWindow, layout.UseTitleRect(TitledRowOfTheSecond));

        stage.World.Inner.Achievements.Received(1).SelectTitle("slayer");
    }

    [Fact]
    public void TheCodex_DrawsWhatTheNewCharacterFound()
    {
        using WindowRecordStage stage = new();
        Change(stage, static s => s.Hud.CodexWindow, static s => s.Hud.CodexWindow.Open());
    }

    [Fact]
    public void TheForge_DrawsAndUpgradesThePieceOfTheNewCharacter()
    {
        using WindowRecordStage stage = new();
        Change(
            stage,
                        static s => s.Hud.ForgeWindow, static s => s.Hud.State.Windows.Open(s.Hud.ForgeWindow));

        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(ScreenWidth, ScreenHeight);
        Click(stage.Hud.ForgeWindow, Piece(0));
        Click(stage.Hud.ForgeWindow, ForgeAnvilLayout.GetSeriesButtonRect(ox, oy));

        stage.World.Inner.Forge.ReceivedCalls()
            .Where(static call => call.GetMethodInfo().Name == "TryUpgrade")
            .Select(static call => (ushort)call.GetArguments()[0]!)
            .Should().Equal(0);
    }

    [Fact]
    public void TheCraftingTab_DrawsWhatTheNewCharacterCanMake()
    {
        using WindowRecordStage stage = new();
        Change(stage, static s => s.Hud.PlayerWindow, static s => _ = s.Hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Crafting));
    }

    [Fact]
    public void TheWorldMap_DrawsAndPingsFromTheNewWorld()
    {
        using WindowRecordStage stage = new();
        Change(
            stage,
                        static s => s.Hud.WorldMapWindow,
            static s => s.Hud.WorldMapWindow.OpenWorldMapModal(),
            after: static s => s.Hud.WorldMapWindow.OpenWorldMapModal());

        float tileSize = new ChunkWorld2D(new ProceduralWorldGenerator(1UL)).TileSize;
        stage.Hud.WorldMapWindow.Map.Camera.Centre.Should().Be(PositionOf(Side.Second) / tileSize);
        WorldMapLayout layout = WorldMapLayout.Compute(ScreenWidth, ScreenHeight);
        HudWindowInput input = new(WindowRecordStage.Middle(layout.MapViewport), ScreenWidth, ScreenHeight, PingPressed: true);
        stage.Hud.WorldMapWindow.HandleInput(in input);
        Vector2 middle = PositionOf(Side.Second) / tileSize;
        _ = stage.World.Inner.Parties.Received(1).TryPing((int)middle.X, (int)middle.Y, Arg.Any<PartyPingKind>());
    }

    // Opens the window over the first side, moves the stand-in to the second, and compares what it then draws with what a
    // window built over the second side draws.
    private static void Change(
        WindowRecordStage stage, Func<WindowRecordStage, HudWindow> window, Action<WindowRecordStage> open, Action<WindowRecordStage>? after = null)
    {
        Answer(stage, Side.First);
        stage.State.Windows.CloseAll();
        open(stage);
        string before = Draw(stage, window(stage));

        Answer(stage, Side.Second);
        after?.Invoke(stage);
        string drawn = Draw(stage, window(stage));

        using WindowRecordStage fresh = new();
        Answer(fresh, Side.Second);
        fresh.State.Windows.CloseAll();
        open(fresh);
        string expected = Draw(fresh, window(fresh));

        drawn.Should().Be(expected, "the window that stayed open draws the new world and character");
        drawn.Should().NotBe(before, "else the check above proves nothing");
        stage.World.Inner.ClearReceivedCalls();
    }

    private static string Draw(WindowRecordStage stage, HudWindow window)
    {
        stage.Draw(window, ScreenWidth, ScreenHeight, at: 100f);
        return FrameRecorder.Record(() => stage.Draw(window, ScreenWidth, ScreenHeight, at: 100f));
    }

    private static void Click(HudWindow window, RectangleF rect, HudMouseButton button = HudMouseButton.Left)
    {
        bool right = button == HudMouseButton.Right;
        HudWindowInput input = new(WindowRecordStage.Middle(rect), ScreenWidth, ScreenHeight, LeftPressed: !right, RightPressed: right);
        window.HandleInput(in input);
    }

    private static Vector2 PositionOf(Side side) => side == Side.First ? new Vector2(320f, 320f) : new Vector2(1600f, 960f);

    private static int BagSlotOf(Side side) => PlayerInventoryLayout.BackpackStart + (side == Side.First ? 1 : 2);

    private static ulong TraderOf(Side side) => side == Side.First ? 11UL : 12UL;

    private static void Answer(WindowRecordStage stage, Side side)
    {
        SubstituteWorldSession world = stage.World;
        bool first = side == Side.First;
        ulong seed = first ? 1337UL : 4242UL;
        ChunkWorld2D chunks = new(new ProceduralWorldGenerator(seed));
        Vector2 at = PositionOf(side);
        world.WorldId = first ? "skyhaven" : "overworld";
        world.Inner.WorldSeed.Returns(seed);
        world.Inner.ChunkWorld.Returns(chunks);
        world.Inner.IsReady.Returns(true);
        world.Inner.LocalPlayerInterpolatedPosition.Returns(at);
        world.Inner.ActiveCharacterName.Returns(first ? "Lan" : "Minh");
        world.Inner.LocalPlayerGold.Returns(first ? 500_000L : 900_000L);
        world.Inner.IsNearForgeStation(Arg.Any<float>()).Returns(true);

        Array.Clear(world.Inventory);
        world.Inventory[0] = new ItemSlot(first ? StarterGameCatalog.IronSword : 3U, 1, Durability: 40f, UpgradeLevel: first ? (byte)4 : (byte)1);
        world.Inventory[BagSlotOf(side)] = new ItemSlot(first ? 1U : 2U, first ? 5 : 9);

        // What the first recipe is made of, so the crafting tab counts another stock on each side.
        world.Inventory[PlayerInventoryLayout.BackpackStart + 5] = new ItemSlot(StarterGameCatalog.WoodLog, first ? 1 : 30);

        ItemSlot[] held = new ItemSlot[27];
        held[1] = new ItemSlot(first ? 1U : 2U, first ? 3 : 7);
        int tileX = (int)MathF.Floor(at.X / chunks.TileSize);
        int tileY = (int)MathF.Floor(at.Y / chunks.TileSize);
        world.Inner.Storage.Active.Returns(new ChestView(tileX, tileY, 27, held));
        world.Inner.Storage.TryTake(default, default, default, default).ReturnsForAnyArgs(true);

        world.Inner.Auction.Active.Returns(new AuctionContents(
            new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 1,
            [new AuctionEntry(first ? 11UL : 21UL, first ? 50L : 90L, 600, first ? "Ann" : "Bich", false, new ItemSlot(first ? 4U : 2U, 3))],
            [], []));
        world.Inner.Auction.TryBuy(default, default).ReturnsForAnyArgs(true);
        world.Inner.RemoteEntities.Returns(
        [
            new RemoteEntityView(7UL, EntityKind.Npc, "auctioneer", at, Vector2.Zero, 20f, 100f, 100f),
            new RemoteEntityView(TraderOf(side), EntityKind.Npc, "trader", at, Vector2.Zero, 20f, 100f, 100f),
        ]);
        world.Inner.Trading.ActiveTrader.Returns(TraderViews.Of(
            TraderOf(side), TraderKind.Merchant, 1L, ManualClock.DefaultStart + s_restockIn, [first ? (ushort)1 : (ushort)2], [first ? 40 : 75],
            [4], [], [], canRepair: false));
        world.Inner.Trading.TryOpen(default).ReturnsForAnyArgs(true);
        world.Inner.GetNpcCapabilities(Arg.Any<ushort>()).Returns(NpcCapabilities.Auction);

        world.Inner.PlayerTrade.Active.Returns(new PlayerTradeView(
            first ? 1U : 2U, PlayerTradePhase.Open, 2UL, first ? "Ann" : "Bich", 1U, DateTimeOffset.UnixEpoch, false, false, false, false,
            0L, first ? 0L : 25L, [], []));

        world.Inner.Codex.View.Returns(first ? CodexView.Empty : new CodexView(uint.MaxValue, [], [1, 2, 3], []));
        world.Inner.Achievements.Catalog.Returns(AchievementCatalog.Embedded);
        world.Inner.Achievements.View.Returns(new AchievementView(
            [], FrozenSet.Create(first ? "boss_8" : "kill_1000"), string.Empty));
    }
}
