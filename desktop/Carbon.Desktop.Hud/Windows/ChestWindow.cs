// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Storage;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The storage chest window (ADR-072).</summary>
public sealed class ChestWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly ItemCard _card = new();

    internal ChestWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Chest;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (state.DisplayedChest is ChestView chest)
        {
            ChestModalWidget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.Art, f.ScreenProj, f.World, chest, state.ChestDragBagSlot, state.ChestDragChestSlot, f.ViewportWidth, f.ViewportHeight, f.Mouse, f.TransitionAlpha, state.PointerDown);
            if (state.ChestDragBagSlot < 0 && state.ChestDragChestSlot < 0 && f.Mouse is { } mouse &&
                ChestModalWidget.TryGetHovered(mouse, chest, f.World, f.ViewportWidth, f.ViewportHeight, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                RectangleF window = ChestModalWidget.Window(f.ViewportWidth, f.ViewportHeight, chest.Capacity);
                _card.Render(f.SpriteBatch, f.Geometry, f.Fonts, f.ScreenProj, f.World, in item, in anchor, in window, f.ViewportWidth, f.ViewportHeight, bagSlot);
            }
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        int capacity = (_surface.State.DisplayedChest ?? _surface.State.Chest)?.Capacity ?? ChestLayout.SingleChestSlots;
        (float ox, float oy) = ChestLayout.Origin(width, height, capacity);
        return ChestLayout.CloseRect(ox, oy).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) =>
        ChestLayout.Contains(mouse, width, height, (_surface.State.DisplayedChest ?? _surface.State.Chest)?.Capacity ?? ChestLayout.SingleChestSlots);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        int capacity = _surface.State.Chest?.Capacity ?? ChestLayout.SingleChestSlots;
        (float ox, float oy) = ChestLayout.Origin(width, height, capacity);
        targets.Add(ChestLayout.TakeAllRect(ox, oy));
        targets.Add(ChestLayout.StoreMatchingRect(ox, oy));
        targets.Add(ChestLayout.CloseRect(ox, oy));
    }
}
