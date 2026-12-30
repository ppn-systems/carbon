// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Gameplay.Input;
using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Exchange;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Input;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A closed chest and a full bag are said in words (prompt 240).</summary>
[Collection("GameText")]
public sealed class ChestRefusalTests : IDisposable
{
    private readonly RecordingWorldSession _world = new() { World = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)) };
    private readonly IChestSession _storage = Substitute.For<IChestSession>();
    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;
    private readonly ILocalizer _previous = GameText.Current;

    public ChestRefusalTests()
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage("en");
        GameText.Current = localizer;
        _world.Chests = _storage;
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);
    }

    public void Dispose()
    {
        GameText.Current = _previous;
        _hud.Dispose();
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(ItemOpCode.OpenChest, OpStatus.Conflict, "chest.locked_by_boss")]
    [InlineData(ItemOpCode.OpenChest, OpStatus.Forbidden, "chest.error.not_yours")]
    [InlineData(ItemOpCode.TransferChestItem, OpStatus.InventoryFull, "refusal.bag_full")]
    [InlineData(ItemOpCode.TransferChestItem, OpStatus.Conflict, "chest.error.not_moved")]
    [InlineData(ItemOpCode.TransferChestItem, OpStatus.Forbidden, "chest.error.transfer_forbidden")]
    public void ARefusedChestRequest_HasItsOwnSentence(ushort opCode, OpStatus status, string key)
    {
        RefusalNotices.KeyFor(opCode, status).Should().Be(key);
        GameText.Get(key).Should().NotBe(key);
    }

    [Fact]
    public void AShutSeaChest_SaysItsGuardsHoldIt()
    {
        HudNotice? said = null;
        RefusalNotices notices = new(notice => said = notice, static () => 0L) { AskedSeaChest = static () => true };

        using MutationResult result = new() { RequestOpCode = ItemOpCode.OpenChest, Status = OpStatus.Conflict };

        notices.OnResult(result);

        said!.Value.Text.Should().Be(GameText.Get("chest.sea_guarded")).And.NotBe("chest.sea_guarded");
    }

    [Fact]
    public void TakingWithAFullBag_IsSaidBeforeTheRequest()
    {
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            _world[i] = new ItemSlot(4U, 999);
        }

        ItemSlot[] held = new ItemSlot[27];
        held[0] = new ItemSlot(5U, 1);
        Vector2 me = _world.LocalPlayerInterpolatedPosition;
        float tile = _world.ChunkWorld.TileSize;
        _storage.Active.Returns(new ChestView((int)MathF.Floor(me.X / tile), (int)MathF.Floor(me.Y / tile), 27, held));
        _hud.ChestWindow.Sync(_world, 0.1f);
        RectangleF slot = ChestLayout.For(1280, 720, 27).SlotRect(0);
        Vector2 at = new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));

        _hud.Input.DeliverInput(_world, WindowFrames.Of(Press(at, down: true), 1280, 720));
        _hud.Input.DeliverInput(_world, WindowFrames.Of(Press(at, down: false), 1280, 720));

        _ = _storage.DidNotReceive().TryTake(Arg.Any<byte>(), Arg.Any<ushort>(), Arg.Any<ushort>(), Arg.Any<ushort>());
        _hud.Toasts.Count.Should().Be(1);
        _hud.Toasts.DisplayText(0).Should().Be(GameText.Get("chest.error.bag_full"));
    }

    [Fact]
    public void ARightLostWhileTheChestIsOpen_IsSaid()
    {
        _ = _storage.TryTakeAccessLost().Returns(true);

        new NearbyStorage(_world, _hud).Sync();

        _hud.Toasts.Count.Should().Be(1);
        _hud.Toasts.DisplayText(0).Should().Be(GameText.Get("chest.access_lost"));
    }

    [Fact]
    public void AChestThatAnswersLate_IsClosed_AndTheOpenPlayerTradeStays()
    {
        _hud.PlayerTradeWindow.Show(new PlayerTradeView(
            1U, PlayerTradePhase.Open, 2UL, "Ann", 1U, DateTimeOffset.UnixEpoch, false, false, false, false, 0L, 0L, [], []));
        Vector2 me = _world.LocalPlayerInterpolatedPosition;
        float tile = _world.ChunkWorld.TileSize;
        ChestView? reply = new((int)MathF.Floor(me.X / tile), (int)MathF.Floor(me.Y / tile), 27, new ItemSlot[27]);
        _storage.Active.Returns(_ => reply);
        _storage.When(chest => chest.Close()).Do(_ => reply = null);
        _hud.ChestWindow.Sync(_world, 0.1f);
        _hud.ChestWindow.Sync(_world, 0.1f);

        _hud.State.Windows.Current.Should().BeSameAs(_hud.PlayerTradeWindow);
        _storage.Received(1).Close();
    }

    private static DesktopInputFrame Press(Vector2 mouse, bool down) => new(
        MoveDirection: Vector2.Zero,
        Sprint: false,
        ZoomMultiplier: null,
        JumpPressed: false,
        LeftClickPressed: down,
        LeftMouseDown: down,
        RightClickPressed: false,
        RightMouseDown: false,
        ShiftHeld: false,
        ScrollSlotDelta: 0,
        MouseScreenPosition: mouse,
        NumberSlotPressed: null,
        SkillSlotPressed: null,
        ToggleInventoryPressed: false,
        CycleTargetPressed: false,
        InteractOrPickupPressed: false,
        DropItemPressed: false,
        ToggleCraftPressed: false,
        ToggleForgePressed: false,
        ToggleMinimapPressed: false,
        ToggleRestPressed: false,
        ToggleHudPressed: false,
        HarvestPressed: false,
        ToggleDoorPressed: false,
        DemolishStructurePressed: false,
        ToggleDebugPressed: false,
        ScreenshotPressed: false,
        EscapePressed: false);
}
