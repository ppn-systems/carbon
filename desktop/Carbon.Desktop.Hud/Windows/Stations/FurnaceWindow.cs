// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Economy.Smelting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The furnace window (ADR-053).</summary>
public sealed class FurnaceWindow : HudServerWindow<FurnaceView>
{
    private readonly HudSurface _surface;
    private DateTimeOffset _now;
    private readonly FurnaceModalWidget _widget = new();
    private readonly ItemCardPopup _card = new();

    private readonly FurnaceGestures _gestures;

    private readonly IFurnaceSession _smelting;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldTerrainView _terrain;

    internal FurnaceWindow(HudSurface surface, ToastFeedWidget toasts,
        IFurnaceSession smelting, IWorldInventoryView inventory, IWorldTerrainView terrain)
    {
        _smelting = smelting;
        _inventory = inventory;
        _terrain = terrain;
        _surface = surface;
        _gestures = new FurnaceGestures(this, toasts);
    }

    /// <summary>Gets or sets the bag slot being dragged in the window, or -1.</summary>
    public int DragSlot { get; set; } = -1;

    internal override bool IsCarryingStack => this.DragSlot >= 0;

    internal override void OnClosed() => this.DragSlot = -1;

    internal override FurnaceView? Active(IWorldSession session) => _smelting.Active;

    internal override void Dismiss(IWorldSession session) => _smelting.Close();

    internal override bool IsInReach(IWorldSession session, FurnaceView view) =>
        StationWindowReach.CanStillReach(_terrain, view.TileX, view.TileY);

    internal override void Followed(IWorldSession session, FurnaceView? active)
    {
        _now = _smelting.Now;
        if (active is null)
        {
            _gestures.Reset();
        }
    }

    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.Content is FurnaceView furnace)
        {
            _gestures.Handle(_inventory, _smelting, furnace, in input);
        }
    }

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (this.Displayed is FurnaceView furnace)
        {
            _widget.Render(in f, furnace, this.DragSlot, _now, state.PointerDown);
            if (this.DragSlot < 0 && f.Mouse is { } mouse &&
                _widget.TryGetHovered(mouse, furnace, f.World, f.ViewportWidth, f.ViewportHeight, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                _card.Render(f.CardSurface, in item, in anchor, bagSlot);
            }
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => FurnaceLayout.For(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => FurnaceLayout.For(width, height).Window.Contains(mouse);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        targets.Add(FurnaceLayout.For(width, height).Close);
}
