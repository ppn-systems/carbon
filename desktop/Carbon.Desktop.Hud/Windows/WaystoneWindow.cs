// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Travel;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Travel;
using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The waystone window: where the stone can take the player (ADR-126).</summary>
public sealed class WaystoneWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly WaystoneModalWidget _widget = new();
    private string _worldId = string.Empty;

    internal WaystoneWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Waystones;

    internal override int FocusPage => _surface.State.WaystonePage;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(
            f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, f.World, _worldId, _surface.State, f.ViewportWidth, f.ViewportHeight,
            f.Mouse, _surface.State.PointerDown);
    }

    /// <summary>Opens the window at a waystone and asks the server where it can take the player.</summary>
    public void Open(IWorldReadModel world, string worldId, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(worldId);
        this.Show(worldId, tileX, tileY);
        _ = world.Travel.TrySendWaystoneCommand(WaystoneCommandKind.List, tileX, tileY, string.Empty);
    }

    /// <summary>Shows the window at a waystone without asking for its list.</summary>
    internal void Show(string worldId, int tileX, int tileY)
    {
        _worldId = worldId;
        _surface.State.OpenWaystone(tileX, tileY);
    }

    internal override bool HandleWheel(in HudPointer p, int notches)
    {
        HudUiState state = _surface.State;
        WaystoneView view = p.World.Travel.Waystones;
        if (!WaystoneWindowModel.IsFor(in view, state.WaystoneTile) || !WaystoneWindowLayout.Contains(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            return false;
        }

        state.WaystonePage = Math.Clamp(state.WaystonePage + Math.Sign(notches), 0, WaystoneWindowModel.PageCount(view.Entries!.Length) - 1);
        return true;
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = WaystoneWindowLayout.Panel(width, height);
        return WaystoneWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => WaystoneWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        HudUiState state = _surface.State;
        RectangleF panel = WaystoneWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        WaystoneView view = p.World.Travel.Waystones;
        state.WaystoneName.IsFocused = false;
        if (!panel.Contains(p.Mouse) || WaystoneWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            state.ShowWaystoneModal = false;
            return true;
        }

        if (!WaystoneWindowModel.IsFor(in view, state.WaystoneTile))
        {
            return true;
        }

        (int tileX, int tileY) = state.WaystoneTile;
        int pages = WaystoneWindowModel.PageCount(view.Entries!.Length);
        int here = WaystoneWindowModel.Here(in view, _worldId);
        RectangleF pager = WaystoneWindowLayout.Pager(in panel);
        int turn = UiPager.HitTest(in pager, p.Mouse, state.WaystonePage, pages);
        if (turn != 0)
        {
            state.WaystonePage += turn;
        }
        else if (here >= 0 && WaystoneWindowLayout.NameField(in panel).Contains(p.Mouse))
        {
            state.WaystoneName.IsFocused = true;
        }
        else if (here >= 0 && WaystoneWindowLayout.Rename(in panel).Contains(p.Mouse))
        {
            _ = p.World.Travel.TrySendWaystoneCommand(WaystoneCommandKind.Rename, tileX, tileY, state.WaystoneName.Text);
        }
        else
        {
            for (int row = 0; row < WaystoneWindowLayout.Rows; row++)
            {
                int entry = WaystoneWindowModel.EntryAt(in view, Math.Min(state.WaystonePage, pages - 1), row);
                if (entry >= 0 && entry != here && WaystoneWindowLayout.Row(in panel, row).Contains(p.Mouse))
                {
                    string target = WorldPortalTargets.WaystoneTravelPrefix + NumberText.Ungrouped(view.Entries[entry].Id);
                    _ = p.Controller.RequestPortalInteractAsync(target, tileX, tileY);
                    state.ShowWaystoneModal = false;
                    break;
                }
            }
        }

        return true;
    }

    internal override TextFieldBuffer? TextField => _surface.State.WaystoneName;

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        HudUiState state = _surface.State;
        WaystoneView view = world.Travel.Waystones;
        RectangleF panel = WaystoneWindowLayout.Panel(width, height);
        if (WaystoneWindowModel.IsFor(in view, state.WaystoneTile))
        {
            int pages = WaystoneWindowModel.PageCount(view.Entries!.Length);
            int here = WaystoneWindowModel.Here(in view, _worldId);
            for (int row = 0; row < WaystoneWindowLayout.Rows; row++)
            {
                int entry = WaystoneWindowModel.EntryAt(in view, Math.Min(state.WaystonePage, pages - 1), row);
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
