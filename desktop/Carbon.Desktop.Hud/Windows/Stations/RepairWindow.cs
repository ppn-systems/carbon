// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Desktop.Hud.Economy.Repair;
using Carbon.Desktop.Hud.Economy.Stations;
using Carbon.Desktop.Hud.Elements;
using Carbon.Economy.Vendor;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The repair window (ADR-028).</summary>
public sealed class RepairWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly RepairModalWidget _widget = new();

    // What the window showed when it closed, drawn while it leaves.
    private readonly RepairWindowState _closing = new();

    private readonly StationSwitch _switch;

    private readonly IRepairSession _repair;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldEconomyView _economy;

    internal RepairWindow(HudSurface surface, StationSwitch stations,
        IRepairSession repair, IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _repair = repair;
        _inventory = inventory;
        _economy = economy;
        _surface = surface;
        _switch = stations;
    }

    /// <summary>Gets the window's state and rules (ADR-028).</summary>
    public RepairWindowState State { get; } = new();

    /// <summary>Closes every window and opens this one for <paramref name="venue"/>.</summary>
    public void Open(RepairVenue venue)
    {
        this.Registry.CloseAll();
        this.State.Begin(venue);
        this.Registry.Open(this);
    }

    /// <summary>Opens the window at the best place in reach (<see cref="RepairPlaces.Best"/>).</summary>
    public void OpenBest() => this.Open(RepairPlaces.Best(_economy));

    /// <summary>Closes the window when it is open, or opens it at the best place in reach (the repair key).</summary>
    public void Toggle()
    {
        if (this.IsOpen)
        {
            this.Registry.Close(this);
            return;
        }

        this.OpenBest();
    }

    // Advances the animation and takes in what the server answered.
    internal override void Sync(IWorldSession session, float dt) => this.State.Update(dt, _repair);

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

        (float ox, float oy) = RepairLayout.Origin(input.ViewportWidth, input.ViewportHeight);
        if (_switch.TryPress(input.Mouse, RepairLayout.Window(ox, oy), StationScreen.Repair, _economy))
        {
            return;
        }

        if (RepairVenueTabs.TryHit(input.Mouse, ox, oy, _economy, out RepairVenue venue))
        {
            this.State.ChangeVenue(venue);
            return;
        }

        switch (this.State.HandleClick(input.Mouse, _inventory, input.ViewportWidth, input.ViewportHeight))
        {
            case RepairTarget.Close:
                this.Registry.Close(this);
                break;
            case RepairTarget.RepairFull:
                _ = this.State.TryStart(_inventory, _economy, _repair, partial: false);
                break;
            case RepairTarget.RepairPartial:
                _ = this.State.TryStart(_inventory, _economy, _repair, partial: true);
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
            (float ox, float oy) = RepairLayout.Origin(f.ViewportWidth, f.ViewportHeight);
            RectangleF window = RepairLayout.Window(ox, oy);
            StationOffer offer = StationScreens.Read(f.World, StationScreen.Repair);
            _widget.Render(in f, repair, f.World, state.PointerDown, offer, _surface.Settings.Display.ReduceFlashes);
            _switch.DrawTip(in f, in window, in offer);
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
        RectangleF window = RepairLayout.Window(ox, oy);
        StationSwitch.CollectFocus(targets, in window, StationScreens.Read(_economy, StationScreen.Repair));
        RepairVenueTabs.CollectFocus(targets, ox, oy, _economy);
    }
}
