// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Desktop.VectorArt;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Gameplay.Repair;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Repair;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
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
        CraftingModalWidget widget = new();
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(Width, Height);
        widget.CollectFocus(new HudFocusTargets(), _world, Width, Height);
        RectangleF thumb = UiScrollBar.ThumbRect(CraftingModalLayout.GetScrollTrackRect(in layout), widget.Browser.List.Range);
        _ = widget.TryHandleClick(Center(thumb), _world, Width, Height, out _, out _);
        widget.Drag(Center(thumb) + new Vector2(0f, 100f), Width, Height);
        int dragged = widget.Browser.List.Range.First;
        dragged.Should().BePositive();

        Vector2 row = Center(ListRows.Of(CraftingModalLayout.GetListBounds(in layout), 0));
        _ = widget.TryHandleClick(row, _world, Width, Height, out _, out _);
        widget.Drag(row, Width, Height);

        widget.Browser.List.Range.First.Should().Be(dragged);
    }

    [Fact]
    public void Forge_PressOutsideTheBarAfterAThumbDrag_DoesNotMoveTheList()
    {
        this.Damage(ForgeAnvilLayout.MaxVisibleGearRows + 4);
        ForgeAnvilModalWidget widget = new();
        _ = widget.ResolveTargetSlot(_world);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        RectangleF track = ForgeAnvilLayout.GetScrollTrackRect(ox, oy);
        Vector2 grab = new(Center(track).X, track.Y + 2f);
        _ = widget.TrySelectGearAt(grab, _world, Width, Height);
        widget.Drag(grab + new Vector2(0f, track.Height), Width, Height);

        widget.BeginPress();
        widget.Scroll(-100);
        widget.Drag(grab + new Vector2(0f, track.Height), Width, Height);

        widget.TrySelectGearAt(Center(ListRows.Of(ForgeAnvilLayout.GetListBounds(ox, oy), 0)), _world, Width, Height).Should().BeTrue();
        widget.ResolveTargetSlot(_world).Should().Be(BagStart, "the list stayed at its top");
    }

    [Fact]
    public void Repair_HeldPointerOnTheThumb_DragsTheListAndANewPressEndsTheDrag()
    {
        this.Damage(RepairLayout.MaxRows + 4);
        using HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), new HudUiState());
        hud.RepairWindow.Open(RepairVenue.Station);
        using UiScaleState scale = new(static () => null);
        RepairInteraction interaction = new(_world, hud.State.Windows, hud.RepairWindow, new DesktopOptions(), scale);
        (float ox, float oy) = RepairLayout.Origin(Width, Height);
        Vector2 row = Center(RepairLayout.ItemRowRect(ox, oy, 0));
        interaction.HandleWindowInput(Pointer(row, pressed: true), Width, Height);
        RectangleF track = RepairLayout.ScrollTrack(ox, oy);
        Vector2 grab = new(Center(track).X, track.Y + 2f);

        interaction.HandleWindowInput(Pointer(grab, pressed: true), Width, Height);
        interaction.HandleWindowInput(Pointer(grab + new Vector2(0f, track.Height), pressed: false), Width, Height);

        hud.RepairWindow.State.Range.First.Should().Be(hud.RepairWindow.State.Range.Max).And.BePositive();
        interaction.HandleWindowInput(Pointer(row, pressed: true), Width, Height);
        hud.RepairWindow.State.Scroll(-100);
        interaction.HandleWindowInput(Pointer(row, pressed: false), Width, Height);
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

    private void Damage(int count)
    {
        uint sword = _items.Rules.ItemCatalog.ResolveId("iron_sword");
        for (int i = 0; i < count; i++)
        {
            _world.Inventory[BagStart + i] = new ItemSlot(sword, 1, InstanceId: (ulong)(i + 1), Durability: 20f);
        }
    }
}
