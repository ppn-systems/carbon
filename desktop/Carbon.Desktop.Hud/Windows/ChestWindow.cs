// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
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

    internal override HudModalKind Kind => HudModalKind.Chest;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (state.DisplayedChest is ChestView chest)
        {
            _widget.Render(in f, chest, state.ChestDragBagSlot, state.ChestDragChestSlot, state.PointerDown);
            if (state.ChestDragBagSlot < 0 && state.ChestDragChestSlot < 0 && f.Mouse is { } mouse &&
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
        ChestLayout.For(width, height, (_surface.State.DisplayedChest ?? _surface.State.Chest)?.Capacity ?? ChestLayout.SingleChestSlots);
}
