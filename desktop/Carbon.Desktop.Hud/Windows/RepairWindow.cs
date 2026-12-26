// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Repair;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The repair window (ADR-028).</summary>
public sealed class RepairWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly RepairModalWidget _widget = new();

    // What the window showed when it closed, drawn while it leaves.
    private readonly RepairWindowState _closing = new();

    internal RepairWindow(HudSurface surface) => _surface = surface;

    /// <summary>Gets the window's state and rules (ADR-028).</summary>
    public RepairWindowState State { get; } = new();

    /// <summary>Closes every window and opens this one for <paramref name="venue"/>.</summary>
    public void Open(RepairVenue venue)
    {
        this.Registry.CloseAll();
        this.State.Begin(venue);
        this.Registry.Open(this);
    }

    internal override void OnClosed() => _closing.CopyDisplayFrom(this.State);

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        RepairWindowState repair = this.IsOpen ? this.State : _closing;
        if (repair.Venue != RepairVenue.None)
        {
            _widget.Render(in f, repair, f.World, state.PointerDown, _surface.Settings.Display.ReduceFlashes);
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        (float ox, float oy) = RepairLayout.Origin(width, height);
        return RepairLayout.CloseRect(ox, oy).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => RepairModalWidget.ContainsPoint(mouse, width, height);

    internal override bool HandleWheel(in HudPointer p, int notches)
    {
        this.State.Scroll(notches);
        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        (float ox, float oy) = RepairLayout.Origin(width, height);
        RepairWindowState repair = this.State;
        for (int i = 0; i < RepairLayout.MaxRows && repair.Range.First + i < repair.Damaged.Count; i++)
        {
            targets.Add(RepairLayout.ItemRowRect(ox, oy, i));
        }

        ScrollBarFocus.AddPages(targets, RepairLayout.ScrollTrack(ox, oy), repair.Range);
        targets.Add(RepairLayout.FullButtonRect(ox, oy));
        targets.Add(RepairLayout.PartialButtonRect(ox, oy));
        targets.Add(RepairLayout.CloseRect(ox, oy));
    }
}
