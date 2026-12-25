// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Storage;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The storage chest window (ADR-072).</summary>
public sealed class ChestWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly ItemCardPopup _card = new();
    private readonly ChestModalWidget _widget = new();

    internal ChestWindow(HudSurface surface) => _surface = surface;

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

    private ChestView? _view;

    /// <summary>Gets what the open window shows, or <see langword="null"/> while it is closed.</summary>
    public ChestView? Chest => this.IsOpen ? _view : null;

    /// <summary>Gets what the window draws: kept after it closed until its closing animation is over.</summary>
    public ChestView? Displayed => _view;

    /// <summary>Shows <paramref name="view"/> in the window, opening it, or closes it for <see langword="null"/>.</summary>
    public void Show(ChestView? view)
    {
        if (view is null)
        {
            this.Registry.Close(this);
            return;
        }

        _view = view;
        this.Registry.Open(this);
    }

    internal override void OnFadeEnded() => _view = null;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (this.Displayed is ChestView chest)
        {
            _widget.Render(in f, chest, this.DragBagSlot, this.DragChestSlot, state.PointerDown);
            if (this.DragBagSlot < 0 && this.DragChestSlot < 0 && f.Mouse is { } mouse &&
                _widget.TryGetHovered(mouse, chest, f.World, f.ViewportWidth, f.ViewportHeight, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                _card.Render(in f, in item, in anchor, bagSlot);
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
