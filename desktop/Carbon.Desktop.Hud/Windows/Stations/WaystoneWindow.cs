// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Travel;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The waystone window: where the stone can take the player (ADR-126).</summary>
public sealed class WaystoneWindow : HudWindow, IWaystoneStone
{
    private readonly HudSurface _surface;
    private readonly WaystoneModalWidget _widget;
    private string _worldId = string.Empty;

    private readonly ITravelSession _travel;
    private readonly IWorldTerrainView _terrain;
    private readonly IPortalRequests _portals;

    internal WaystoneWindow(HudSurface surface, KnownVillages? villages,
        ITravelSession travel, IWorldTerrainView terrain, IPortalRequests portals)
    {
        _travel = travel;
        _terrain = terrain;
        _portals = portals;
        _surface = surface;
        _widget = new WaystoneModalWidget(villages);
    }

    internal override bool TakesPointerOnly => true;

    /// <summary>Gets the tile of the waystone the window was opened at.</summary>
    public (int TileX, int TileY) Tile { get; private set; }

    /// <summary>Gets or sets the page of destinations shown.</summary>
    public int Page { get; set; }

    /// <summary>Gets the new name being typed for the waystone used.</summary>
    public TextFieldBuffer Name { get; } = new(WaystoneLimits.MaxNameLength, WaystoneNameLetters.Accept);

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && this.Name.IsFocused;

    internal override int FocusPage => this.Page;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(
            f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, _travel, _worldId, this, f.ViewportWidth, f.ViewportHeight,
            f.Mouse, _surface.State.PointerDown);
    }

    /// <summary>Opens the window at a waystone and asks the server where it can take the player.</summary>
    public void Open(ITravelSession travel, string worldId, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(travel);
        ArgumentNullException.ThrowIfNull(worldId);
        this.Show(worldId, tileX, tileY);
        _ = travel.TryListWaystones(tileX, tileY);
    }

    /// <summary>Shows the window at a waystone without asking for its list.</summary>
    internal void Show(string worldId, int tileX, int tileY)
    {
        _worldId = worldId;
        this.Registry.CloseAll();
        this.Tile = (tileX, tileY);
        this.Page = 0;
        this.Name.Clear();
        this.Name.IsFocused = false;
        this.Registry.Open(this);
    }

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches)
    {
        WaystoneView view = _travel.Waystones;
        if (!WaystoneWindowModel.IsFor(in view, this.Tile) || !WaystoneWindowLayout.Contains(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            return false;
        }

        this.Page = Math.Clamp(this.Page + Math.Sign(notches), 0, WaystoneWindowModel.PageCount(view.Entries!.Length) - 1);
        return true;
    }

    // ADR-126: the window belongs to the stone it was opened at.
    internal override bool StaysOpen(IWorldSession session) =>
        StationWindowReach.CanStillReach(_terrain, this.Tile.TileX, this.Tile.TileY, InteractionReach.Of(StructureKind.Waystone));

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = WaystoneWindowLayout.Panel(width, height);
        return WaystoneWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => WaystoneWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        RectangleF panel = WaystoneWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        WaystoneView view = _travel.Waystones;
        this.Name.IsFocused = false;
        if (!panel.Contains(p.Mouse) || WaystoneWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            this.Registry.Close(this);
            return true;
        }

        if (!WaystoneWindowModel.IsFor(in view, this.Tile))
        {
            return true;
        }

        (int tileX, int tileY) = this.Tile;
        int pages = WaystoneWindowModel.PageCount(view.Entries!.Length);
        int here = WaystoneWindowModel.Here(in view, _worldId);
        RectangleF pager = WaystoneWindowLayout.Pager(in panel);
        int turn = UiPager.HitTest(in pager, p.Mouse, this.Page, pages);
        if (turn != 0)
        {
            this.Page += turn;
        }
        else if (here >= 0 && WaystoneWindowLayout.NameField(in panel).Contains(p.Mouse))
        {
            this.Name.IsFocused = true;
        }
        else if (here >= 0 && WaystoneWindowLayout.Rename(in panel).Contains(p.Mouse))
        {
            _ = _travel.TryRenameWaystone(tileX, tileY, this.Name.Text);
        }
        else
        {
            for (int row = 0; row < WaystoneWindowLayout.Rows; row++)
            {
                int entry = WaystoneWindowModel.EntryAt(in view, Math.Min(this.Page, pages - 1), row);
                if (entry >= 0 && entry != here && WaystoneWindowLayout.Row(in panel, row).Contains(p.Mouse))
                {
                    string target = WorldPortalTargets.WaystoneTravelPrefix + NumberText.Ungrouped(view.Entries[entry].Id);
                    _ = _portals.RequestPortalInteractAsync(target, tileX, tileY);
                    this.Registry.Close(this);
                    break;
                }
            }
        }

        return true;
    }

    internal override TextFieldBuffer? TextField => this.Name;

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        WaystoneView view = _travel.Waystones;
        RectangleF panel = WaystoneWindowLayout.Panel(width, height);
        if (WaystoneWindowModel.IsFor(in view, this.Tile))
        {
            int pages = WaystoneWindowModel.PageCount(view.Entries!.Length);
            int here = WaystoneWindowModel.Here(in view, _worldId);
            for (int row = 0; row < WaystoneWindowLayout.Rows; row++)
            {
                int entry = WaystoneWindowModel.EntryAt(in view, Math.Min(this.Page, pages - 1), row);
                if (entry >= 0 && entry != here)
                {
                    targets.Add(WaystoneWindowLayout.Row(in panel, row));
                }
            }

            if (pages > 1)
            {
                RectangleF pager = WaystoneWindowLayout.Pager(in panel);
                targets.Add(UiPager.PreviousRect(in pager));
                targets.Add(UiPager.NextRect(in pager));
            }

            if (here >= 0)
            {
                targets.Add(WaystoneWindowLayout.NameField(in panel));
                targets.Add(WaystoneWindowLayout.Rename(in panel));
            }
        }

        targets.Add(WaystoneWindowLayout.Close(in panel));
    }
}
