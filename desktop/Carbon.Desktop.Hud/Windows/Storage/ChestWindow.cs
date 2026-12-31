// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows.Storage;

/// <summary>The storage chest window (ADR-072).</summary>
public sealed class ChestWindow : HudServerWindow<ChestView>
{
    private readonly HudSurface _surface;
    private readonly ItemCardPopup _card = new();
    private readonly ChestModalWidget _widget = new();

    private readonly ToastFeedWidget _toasts;
    private readonly ChestBulkTransfer _bulk;
    private readonly ChestGestures _gestures;

    private readonly IChestSession _storage;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldTerrainView _terrain;

    internal ChestWindow(HudSurface surface, ToastFeedWidget toasts, TimeProvider time,
        IChestSession storage, IWorldInventoryView inventory, IWorldTerrainView terrain)
    {
        _surface = surface;
        _storage = storage;
        _inventory = inventory;
        _terrain = terrain;
        _toasts = toasts;
        _bulk = new ChestBulkTransfer(time);
        _gestures = new ChestGestures(this, _bulk, toasts);
    }

    /// <summary>Gets or sets the bag slot being dragged in the window, or -1.</summary>
    public int DragBagSlot { get; set; } = -1;

    /// <summary>Gets or sets the chest slot being dragged in the window, or -1.</summary>
    public int DragChestSlot { get; set; } = -1;

    internal override bool IsCarryingStack => this.DragBagSlot >= 0 || this.DragChestSlot >= 0;

    internal override void OnClosed()
    {
        this.DragBagSlot = -1;
        this.DragChestSlot = -1;
    }

    internal override ChestView? Active(IWorldSession session) => _storage.Active;

    internal override void Dismiss(IWorldSession session) => _storage.Close();

    internal override bool IsInReach(IWorldSession session, ChestView view) =>
        StationWindowReach.CanStillReach(_terrain, view.TileX, view.TileY);

    internal override void Followed(IWorldSession session, ChestView? active)
    {
        if (active is null)
        {
            _gestures.Reset();
            _bulk.Stop();
        }
        else if (_bulk.Kind != ChestBulkKind.None)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            _inventory.CopyInventorySlots(bag);
            if (_bulk.Step(active, bag, _storage, _inventory.Items.Rules, _surface.State.Marks.Favorites) is { } reason)
            {
                _toasts.Push(GameText.Get(reason), NoticeTone.Warning);
            }
        }
    }

    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.Content is ChestView chest)
        {
            _gestures.Handle(_inventory, _storage, chest, in input);
        }
    }

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (this.Displayed is ChestView chest)
        {
            _widget.Render(in f, chest, this.DragBagSlot, this.DragChestSlot, state.PointerDown);
            if (this.DragBagSlot < 0 && this.DragChestSlot < 0 && f.Mouse is { } mouse &&
                _widget.TryGetHovered(mouse, chest, f.World, f.ViewportWidth, f.ViewportHeight, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                _card.Render(f.CardSurface, in item, in anchor, bagSlot);
            }
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => this.Layout(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => this.Layout(width, height).Window.Contains(mouse);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        ChestLayout layout = this.Layout(width, height);
        targets.Add(layout.TakeAll);
        targets.Add(layout.StoreMatching);
        targets.Add(layout.Close);
    }

    // While the window closes the chest it showed is the one that sizes it.
    private ChestLayout Layout(int width, int height) =>
        ChestLayout.For(width, height, this.Displayed?.Capacity ?? ChestLayout.SingleChestSlots);
}
