// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Repair;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The repair window (ADR-028).</summary>
public sealed class RepairWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly RepairModalWidget _widget = new();

    internal RepairWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Repair;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (state.DisplayedRepair is { IsOpen: true } repair)
        {
            _widget.Render(in f, repair, f.World, state.PointerDown);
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
        _surface.State.Repair.Scroll(notches);
        return true;
    }

    internal override void HandleDrag(in HudPointer p) => _surface.State.Repair.Drag(p.Mouse, p.ViewportWidth, p.ViewportHeight);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        (float ox, float oy) = RepairLayout.Origin(width, height);
        RepairWindowState repair = _surface.State.Repair;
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
