// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Smelting;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The furnace window (ADR-053).</summary>
public sealed class FurnaceWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly FurnaceModalWidget _widget = new();
    private readonly ItemCardPopup _card = new();

    internal FurnaceWindow(HudSurface surface) => _surface = surface;

    /// <summary>Gets or sets the bag slot being dragged in the window, or -1.</summary>
    public int DragSlot { get; set; } = -1;

    internal override bool IsCarryingStack => this.DragSlot >= 0;

    internal override void OnClosed() => this.DragSlot = -1;

    private FurnaceView? _view;

    /// <summary>Gets what the open window shows, or <see langword="null"/> while it is closed.</summary>
    public FurnaceView? Furnace => this.IsOpen ? _view : null;

    /// <summary>Gets what the window draws: kept after it closed until its closing animation is over.</summary>
    public FurnaceView? Displayed => _view;

    /// <summary>Shows <paramref name="view"/> in the window, opening it, or closes it for <see langword="null"/>.</summary>
    public void Show(FurnaceView? view)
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
        if (this.Displayed is FurnaceView furnace)
        {
            _widget.Render(in f, furnace, this.DragSlot, DateTimeOffset.UtcNow, state.PointerDown);
            if (this.DragSlot < 0 && f.Mouse is { } mouse &&
                _widget.TryGetHovered(mouse, furnace, f.World, f.ViewportWidth, f.ViewportHeight, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                _card.Render(in f, in item, in anchor, bagSlot);
            }
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => FurnaceLayout.For(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => FurnaceLayout.For(width, height).Window.Contains(mouse);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        targets.Add(FurnaceLayout.For(width, height).Close);
}
