// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;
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

    /// <summary>Opens the window at a player station, or closes it when it is open (the <c>N</c> key).</summary>
    public void Toggle()
    {
        if (this.IsOpen)
        {
            this.Registry.Close(this);
            return;
        }

        this.Open(RepairVenue.Station);
    }

    // Advances the animation and takes in what the server answered.
    internal override void Sync(IWorldSession session, float dt) => this.State.Update(dt, session.Repair);

    // A press selects one item or sends its repair, a held one drags the list; the server validates and spends everything.
    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (!input.LeftPressed)
        {
            if (input.LeftHeld)
            {
                this.State.Drag(input.Mouse, input.ViewportWidth, input.ViewportHeight);
            }

            return;
        }

        if (!RepairModalWidget.ContainsPoint(input.Mouse, input.ViewportWidth, input.ViewportHeight))
        {
            this.Registry.Close(this);
            return;
        }

        switch (this.State.HandleClick(input.Mouse, session, input.ViewportWidth, input.ViewportHeight))
        {
            case RepairTarget.Close:
                this.Registry.Close(this);
                break;
            case RepairTarget.RepairFull:
                _ = this.State.TryStart(session, session, session.Repair, partial: false);
                break;
            case RepairTarget.RepairPartial:
                _ = this.State.TryStart(session, session, session.Repair, partial: true);
                break;
            case RepairTarget.None:
            case RepairTarget.Consumed:
            default:
                break;
        }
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

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches)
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
