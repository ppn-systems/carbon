// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Abstractions.World;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Smelting;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Smelting;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a window at a station does with the pointer, and when it puts itself away: another window stands where it would,
/// or the player walked away (prompt 169).
/// </summary>
public sealed class StationWindowTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const ushort Wood = 4;
    private static readonly Vector2 s_far = new(100_000f, 100_000f);

    private readonly SubstituteWorldSession _session = new();
    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;
    private readonly ushort _ore;
    private readonly int _tileX;
    private readonly int _tileY;

    public StationWindowTests()
    {
        SyncedItemCatalog items = new();
        _session.Inner.Items.Returns(items);
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _session.Inner.ChunkWorld.Returns(world);
        _ore = (ushort)items.Rules.ItemCatalog.ResolveId("iron_ore");
        _tileX = 10;
        _tileY = 10;
        this.StandAt(new Vector2((_tileX + 0.5f) * world.TileSize, (_tileY + 0.5f) * world.TileSize));
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);
        _hud.UiScale.Resize(Width, Height);
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private void StandAt(Vector2 position) => _session.Inner.LocalPlayerInterpolatedPosition.Returns(position);

    private int CanvasWidth => _hud.UiScale.CanvasWidth;

    private int CanvasHeight => _hud.UiScale.CanvasHeight;

    private FurnaceView Furnace(ushort output = 0) =>
        new(_tileX, _tileY, 0, 0, 0, 0, output == 0 ? (ushort)0 : _ore, output, 0, 0, 0f, 0f, false, DateTimeOffset.UnixEpoch);

    private ChestView Chest()
    {
        ItemSlot[] slots = new ItemSlot[27];
        slots[0] = new ItemSlot(Wood, 3);
        return new ChestView(_tileX, _tileY, 27, slots);
    }

    [Fact]
    public void Furnace_AClickOnOre_LoadsTheOreSlot_AndADragLoadsTheSlotItIsDroppedOn()
    {
        FurnaceView view = this.Furnace();
        _session.Inner.Smelting.Active.Returns(view);
        _session.Inventory[0] = new ItemSlot(_ore, 3);
        this.Sync(_hud.FurnaceWindow);
        FurnaceLayout layout = FurnaceLayout.For(this.CanvasWidth, this.CanvasHeight);

        this.Drag(this.Deliver, layout.BagRect(0), layout.BagRect(0));
        this.Drag(this.Deliver, layout.BagRect(0), layout.Input);

        _ = _session.Inner.Smelting.Received(2).TryPut(FurnaceSlot.Input, 0, 0, _ore);
    }

    [Fact]
    public void Furnace_AClickOnTheOutput_TakesIt()
    {
        _session.Inner.Smelting.Active.Returns(this.Furnace(output: 2));
        this.Sync(_hud.FurnaceWindow);

        this.Drag(this.Deliver, FurnaceLayout.For(this.CanvasWidth, this.CanvasHeight).Output, default);

        _ = _session.Inner.Smelting.Received(1).TryTake(FurnaceSlot.Output, _ore);
    }

    [Fact]
    public void Chest_AClickMovesAStackAcross_AndADragPicksTheSlot()
    {
        ChestView view = this.Chest();
        _session.Inner.Storage.Active.Returns(view);
        _session.Inventory[0] = new ItemSlot(Wood, 3);
        this.Sync(_hud.ChestWindow);
        ChestLayout layout = ChestLayout.For(this.CanvasWidth, this.CanvasHeight, 27);

        this.Drag(this.Deliver, layout.BagRect(0), layout.BagRect(0));
        this.Drag(this.Deliver, layout.SlotRect(0), layout.SlotRect(0));
        this.Drag(this.Deliver, layout.BagRect(0), layout.SlotRect(5));
        this.Drag(this.Deliver, layout.SlotRect(0), layout.BagRect(7));

        _ = _session.Inner.Storage.Received(1).TryPut(byte.MaxValue, 0, 0, Wood);
        _ = _session.Inner.Storage.Received(1).TryPut(5, 0, 0, Wood);
        _ = _session.Inner.Storage.Received(1).TryTake(0, ushort.MaxValue, 0, Wood);
        _ = _session.Inner.Storage.Received(1).TryTake(0, 7, 0, Wood);
    }

    [Fact]
    public void Bounty_AClickOnAnOfferAcceptsIt_AndTheCrossClosesTheBoard()
    {
        BountyContractView offer = new(0, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Available, Wood, 1, 0, 1, 0UL, 0, 0);
        _session.Inner.Bounties.Board.Returns(new BountyBoardView(1, [offer]));
        _hud.BountyBoardWindow.Open(_session, _tileX, _tileY);
        RectangleF panel = BountyBoardLayout.Panel(this.CanvasWidth, this.CanvasHeight);

        this.Deliver(this.Press(BountyBoardLayout.Button(in panel)), Width, Height);
        this.Deliver(this.Press(BountyBoardLayout.Close(in panel)), Width, Height);

        _ = _session.Inner.Bounties.Received(1).TryAccept(0, _tileX, _tileY);
        _hud.BountyBoardWindow.IsOpen.Should().BeFalse();
    }

    [Theory]
    [InlineData(184f, true)]
    [InlineData(186f, false)]
    public void AWindowOpenedAtAnNpc_StaysOpen_UpToTheSlackPastItsReach(float distance, bool stays)
    {
        const ulong Npc = 7UL;
        Vector2 me = new((_tileX + 0.5f) * 32f, (_tileY + 0.5f) * 32f);
        this.StandAt(me);
        _session.Inner.RemoteEntities.Returns([new RemoteEntityView(Npc, EntityKind.Npc, "npc", me + new Vector2(distance, 0f), Vector2.Zero, 20f, 100f, 100f)]);
        Action[] open =
        [
            () => _hud.SkillMasterWindow.Open(Npc),
            () => _hud.LuckyWheelWindow.Show(Npc),
            () => _hud.TowerWindow.Show(Npc),
            () => _hud.FestivalWindow.Open(Npc),
            () => _hud.QuestWindow.Open(Npc),
        ];

        foreach (Action show in open)
        {
            show();
            HudWindow window = _hud.State.Windows.Current!;

            _hud.State.Windows.CloseOutOfReach(_session);

            window.IsOpen.Should().Be(stays, "{0} stands {1} px away", window.GetType().Name, distance);
        }
    }

    [Fact]
    public void TheQuestBook_OpenedAtNoNpc_AndTheForgePreview_StayWhereverThePlayerIs()
    {
        this.StandAt(s_far);
        _hud.QuestWindow.Open(0UL);
        _hud.State.Windows.CloseOutOfReach(_session);
        _hud.QuestWindow.IsOpen.Should().BeTrue();

        _hud.ForgeWindow.IsPreview = true;
        _hud.State.Windows.Open(_hud.ForgeWindow);
        _hud.State.Windows.CloseOutOfReach(_session);
        _hud.ForgeWindow.IsOpen.Should().BeTrue();

        _hud.ForgeWindow.IsPreview = false;
        _hud.State.Windows.CloseOutOfReach(_session);
        _hud.ForgeWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Furnace_WalkingAway_ClosesItOnTheServer()
    {
        _session.Inner.Smelting.Active.Returns(this.Furnace());
        this.Sync(_hud.FurnaceWindow);
        _hud.FurnaceWindow.IsOpen.Should().BeTrue();
        this.StandAt(s_far);

        this.Sync(_hud.FurnaceWindow);

        _session.Inner.Smelting.Received(1).Close();
        _hud.FurnaceWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Chest_WalkingAway_ClosesItOnTheServer()
    {
        _session.Inner.Storage.Active.Returns(this.Chest());
        this.Sync(_hud.ChestWindow);
        _hud.ChestWindow.IsOpen.Should().BeTrue();
        this.StandAt(s_far);

        this.Sync(_hud.ChestWindow);

        _session.Inner.Storage.Received(1).Close();
        _hud.ChestWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void GuildVault_WalkingAway_ClosesItOnTheServer()
    {
        _session.Social = Substitute.For<ISocialSession>();
        _session.Social.Vault.Active.Returns(new GuildVaultContents(1, 54, 0L, 0L, 100L, 1, new ItemSlot[54], []));
        this.StandAt(s_far);

        this.Sync(_hud.GuildVaultWindow);

        _session.Social.Vault.Received(1).Close();
        _hud.GuildVaultWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Auction_WithNoAuctioneerNear_ClosesItOnTheServer()
    {
        _session.Inner.Auction.Active.Returns(Auction());

        this.Sync(_hud.AuctionWindow);

        _session.Inner.Auction.Received(1).Close();
        _hud.AuctionWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Mail_WithNoMailboxNear_ClosesItOnTheServer()
    {
        _session.Inner.Mail.Active.Returns(Mail());

        this.Sync(_hud.MailWindow);

        _session.Inner.Mail.Received(1).Close();
        _hud.MailWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Bounty_WalkingAway_ClosesTheBoard()
    {
        _session.Inner.Bounties.Board.Returns(BountyBoardView.Empty);
        _hud.BountyBoardWindow.Open(_session, _tileX, _tileY);
        this.StandAt(s_far);

        this.Sync(_hud.BountyBoardWindow);

        _hud.BountyBoardWindow.IsOpen.Should().BeFalse();
    }

    // The server answers late: what the player opened meanwhile stays, and the server is told the window is not shown.
    [Fact]
    public void AViewThatArrivesUnderAnOpenInventory_IsClosed_AndTheInventoryStays()
    {
        _ = _hud.PlayerWindow.OpenOrToggle(_session, PlayerModalTab.Inventory);
        _session.Inner.Smelting.Active.Returns(this.Furnace());
        _session.Inner.Storage.Active.Returns(this.Chest());

        this.Sync(_hud.FurnaceWindow);
        this.Sync(_hud.ChestWindow);

        _session.Inner.Smelting.Received(1).Close();
        _session.Inner.Storage.Received(1).Close();
        _hud.State.Windows.Current.Should().BeSameAs(_hud.PlayerWindow);
    }

    // A window no station names, such as the Codex, holds its place too.
    [Fact]
    public void AViewThatArrivesUnderTheCodex_IsClosedOnce_AndTheCodexStays()
    {
        _hud.Input.OpenCodexModal();
        _session.Inner.Smelting.Active.Returns(this.Furnace(), (FurnaceView?)null);
        _session.Inner.Auction.Active.Returns(Auction(), (AuctionContents?)null);

        this.Sync(_hud.FurnaceWindow);
        this.Sync(_hud.FurnaceWindow);
        this.Sync(_hud.AuctionWindow);
        this.Sync(_hud.AuctionWindow);

        _session.Inner.Smelting.Received(1).Close();
        _session.Inner.Auction.Received(1).Close();
        _hud.State.Windows.Current.Should().BeSameAs(_hud.CodexWindow);
    }

    [Fact]
    public void Bounty_Opening_AsksTheBoardWhatHangsOnIt()
    {
        _hud.BountyBoardWindow.Open(_session, _tileX, _tileY);

        _ = _session.Inner.Bounties.Received(1).TryQuery();
    }

    [Fact]
    public void AnotherWindowTakingThePlace_ClosesTheFurnaceOnTheServer()
    {
        _session.Inner.Smelting.Active.Returns(this.Furnace());
        this.Sync(_hud.FurnaceWindow);
        _ = _hud.PlayerWindow.OpenOrToggle(_session, PlayerModalTab.Inventory);

        this.Sync(_hud.FurnaceWindow);

        _session.Inner.Smelting.Received(1).Close();
        _hud.State.Windows.Current.Should().BeSameAs(_hud.PlayerWindow);
    }

    private void Sync(HudWindow window) => window.Sync(_session, 0.1f);

    private void Deliver(DesktopInputFrame input, int width, int height) => _hud.Input.DeliverInput(_session, WindowFrames.Of(in input, width, height));

    private static AuctionContents Auction() => new(new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []);

    private static MailContents Mail() => new(0, 0, [], 20L, 30L, 2, 100_000L);

    // Press on one place, hold over the other, let go there.
    private void Drag(Action<DesktopInputFrame, int, int> window, RectangleF from, RectangleF to)
    {
        if (to.Width <= 0f)
        {
            to = from;
        }

        window(this.Press(from), Width, Height);
        window(this.At(to, down: true), Width, Height);
        window(this.At(to, down: false), Width, Height);
    }

    private DesktopInputFrame Press(RectangleF drawn) => this.At(drawn, down: true) with { LeftClickPressed = true };

    private DesktopInputFrame At(RectangleF drawn, bool down) =>
        default(DesktopInputFrame) with { MouseScreenPosition = _hud.UiScale.ToWindow(drawn.Center), LeftMouseDown = down };
}
