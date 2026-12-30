// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Contracts.Items.Traders;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Windows;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The favourites of the HUD reach the trade basket and the chest window.</summary>
public sealed class FavoriteWiringTests : IAsyncDisposable
{
    private const uint Wood = 4U;
    private readonly RecordingWorldSession _world = new() { World = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)) };
    private readonly HudUiState _state = new();

    public FavoriteWiringTests()
    {
        _state.Marks.Bind(new HeroStore(), Guid.NewGuid());
        _ = _state.Marks.ToggleFavorite(Wood);
        _world[PlayerInventoryLayout.HotbarCount] = new ItemSlot(Wood, 7);
    }

    public ValueTask DisposeAsync() => _world.DisposeAsync();

    [Fact]
    public void TradeBasketOfTheHud_LeavesAMarkedMaterialInTheBag()
    {
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _world.CopyInventorySlots(bag);
        TraderView trader = TraderViews.Of(1UL, TraderKind.Merchant, 1, DateTimeOffset.UnixEpoch, [], [], [], [(ushort)Wood], [2], canRepair: false);

        new TradeBasket().Sale.AddRawMaterials(bag, trader, _world.Items.Rules).Should().Be(1, "wood is a raw material");

        using HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);
        hud.TradeWindow.Basket.Sale.AddRawMaterials(bag, trader, _world.Items.Rules).Should().Be(0);
    }

    [Fact]
    public void QuickStack_NamesTheSlotsOfMarkedItems()
    {
        _world[PlayerInventoryLayout.HotbarCount + 1] = new ItemSlot(5, 3);
        IChestSession storage = Substitute.For<IChestSession>();
        _world.Chests = storage;
        using HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);
        _ = hud.PlayerWindow.OpenOrToggle(_world, PlayerModalTab.Inventory);
        PlayerModalLayout layout = InventoryModalLayout.Compute(1280, 720, showCreativeCatalog: false);
        RectangleF stack = InventoryModalLayout.GetQuickStackButtonRect(in layout);
        HudWindowInput click = new(new Vector2(stack.X + (stack.Width * 0.5f), stack.Y + (stack.Height * 0.5f)), 1280, 720, LeftPressed: true);

        hud.Input.DeliverInput(_world, in click);

        _ = storage.Received(1).TryQuickStack(1UL << PlayerInventoryLayout.HotbarCount);
    }

    [Fact]
    public void ChestStoreMatching_LeavesAMarkedItemInTheBag()
    {
        const ushort Stone = 5;
        _world[PlayerInventoryLayout.HotbarCount + 1] = new ItemSlot(Stone, 3);
        ItemSlot[] held = new ItemSlot[27];
        held[0] = new ItemSlot(Wood, 1);
        held[1] = new ItemSlot(Stone, 1);
        IChestSession storage = Substitute.For<IChestSession>();
        Vector2 me = _world.LocalPlayerInterpolatedPosition;
        float tile = _world.ChunkWorld.TileSize;
        storage.Active.Returns(new ChestView((int)MathF.Floor(me.X / tile), (int)MathF.Floor(me.Y / tile), 27, held));
        _world.Chests = storage;
        using HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);
        hud.ChestWindow.Sync(_world, 0.1f);
        RectangleF button = ChestLayout.For(1280, 720).StoreMatching;

        hud.Input.DeliverInput(_world, WindowFrames.Of(Click(new Vector2(button.X + (button.Width * 0.5f), button.Y + (button.Height * 0.5f))), 1280, 720));
        hud.ChestWindow.Sync(_world, 0.1f);

        _ = storage.Received(1).TryPut(Arg.Any<byte>(), Arg.Any<ushort>(), Arg.Any<ushort>(), Arg.Any<ushort>());
        _ = storage.Received().TryPut(Arg.Any<byte>(), PlayerInventoryLayout.HotbarCount + 1, Arg.Any<ushort>(), Stone);
    }

    private static DesktopInputFrame Click(Vector2 mouse) => new(
        MoveDirection: Vector2.Zero,
        Sprint: false,
        ZoomMultiplier: null,
        JumpPressed: false,
        LeftClickPressed: true,
        LeftMouseDown: true,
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
