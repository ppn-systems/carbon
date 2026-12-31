// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Economy.Repair;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The scroll bars of the windows for making things, and what the pointer finds in the repair window.</summary>
public sealed class MakingWindowScrollTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int BagStart = 9;

    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();

    public MakingWindowScrollTests()
    {
        _items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
        _world.Inner.Items.Returns(_items);
    }

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void Crafting_PressAfterAThumbDrag_DoesNotMoveTheList()
    {
        CraftingModalWidget widget = new(_world, _world, _world, _world, new ItemCardFactory(_world, _world));
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(Width, Height);
        widget.CollectFocus(new HudFocusTargets(), Width, Height);
        RectangleF thumb = UiScrollBar.ThumbRect(CraftingModalLayout.GetScrollTrackRect(in layout), widget.Browser.List.Range);
        _ = widget.TryHandleClick(Center(thumb), Width, Height, out _, out _);
        widget.Drag(Center(thumb) + new Vector2(0f, 100f), Width, Height);
        int dragged = widget.Browser.List.Range.First;
        dragged.Should().BePositive();

        Vector2 row = Center(ListRows.Of(CraftingModalLayout.GetListBounds(in layout), 0));
        _ = widget.TryHandleClick(row, Width, Height, out _, out _);
        widget.Drag(row, Width, Height);

        widget.Browser.List.Range.First.Should().Be(dragged);
    }

    [Fact]
    public void Forge_PressOutsideTheBarAfterAThumbDrag_DoesNotMoveTheList()
    {
        this.Damage(PlayerInventoryLayout.BagLimit, first: 0);
        ForgeAnvilModalWidget widget = new(_world, _world, new ItemCardFactory(_world, _world));
        _ = widget.ResolveTargetSlot();
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        RectangleF track = ForgeAnvilLayout.GetScrollTrackRect(ox, oy);
        Vector2 grab = new(Center(track).X, track.Y + 2f);
        _ = widget.Click(grab, Width, Height);
        widget.Drag(grab + new Vector2(0f, track.Height), Width, Height);

        widget.BeginPress();
        widget.Scroll(-100);
        widget.Drag(grab + new Vector2(0f, track.Height), Width, Height);

        _ = widget.Click(Center(ForgeAnvilLayout.GetGearCellRect(ox, oy, 0)), Width, Height);
        widget.ResolveTargetSlot().Should().Be(0, "the list stayed at its top");
    }

    [Fact]
    public void Repair_HeldPointerOnTheThumb_DragsTheListAndANewPressEndsTheDrag()
    {
        this.Damage(RepairLayout.MaxRows + 4);
        using HudOverlayRenderer hud = new(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), new HudUiState());
        hud.RepairWindow.Open(RepairVenue.Station);
        (float ox, float oy) = RepairLayout.Origin(Width, Height);
        Vector2 row = Center(RepairLayout.ItemRowRect(ox, oy, 0));
        hud.Input.DeliverInput(WindowFrames.Of(Pointer(row, pressed: true), Width, Height));
        RectangleF track = RepairLayout.ScrollTrack(ox, oy);
        Vector2 grab = new(Center(track).X, track.Y + 2f);

        hud.Input.DeliverInput(WindowFrames.Of(Pointer(grab, pressed: true), Width, Height));
        hud.Input.DeliverInput(WindowFrames.Of(Pointer(grab + new Vector2(0f, track.Height), pressed: false), Width, Height));

        hud.RepairWindow.State.Range.First.Should().Be(hud.RepairWindow.State.Range.Max).And.BePositive();
        hud.Input.DeliverInput(WindowFrames.Of(Pointer(row, pressed: true), Width, Height));
        hud.RepairWindow.State.Scroll(-100);
        hud.Input.DeliverInput(WindowFrames.Of(Pointer(row, pressed: false), Width, Height));
        hud.RepairWindow.State.Range.First.Should().Be(0);
    }

    [Fact]
    public void Repair_PointerOnAMaterialRow_FindsItForItsCard()
    {
        (float ox, float oy) = RepairLayout.Origin(Width, Height);
        RepairRequirement[] rows = [new(RepairRequirementKind.Gold, 0U, 1L, 2L), new(RepairRequirementKind.Material, 7U, 1L, 2L)];

        RepairDetail.TryGetHovered(Center(RepairLayout.Requirement(ox, oy, 1)), rows, ox, oy, out uint itemId, out RectangleF anchor).Should().BeTrue();

        itemId.Should().Be(7U);
        anchor.Should().Be(RepairLayout.Requirement(ox, oy, 1));
        RepairDetail.TryGetHovered(Center(RepairLayout.Requirement(ox, oy, 0)), rows, ox, oy, out _, out _).Should().BeFalse("the fee is no item");
    }

    private static Vector2 Center(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private static DesktopInputFrame Pointer(Vector2 at, bool pressed) => default(DesktopInputFrame) with
    {
        MouseScreenPosition = at,
        LeftClickPressed = pressed,
        LeftMouseDown = true,
    };

    private void Damage(int count, int first = BagStart)
    {
        uint sword = _items.Rules.ItemCatalog.ResolveId("iron_sword");
        for (int i = 0; i < count; i++)
        {
            _world.Inventory[first + i] = new ItemSlot(sword, 1, InstanceId: (ulong)(i + 1), Durability: 20f);
        }
    }
}
