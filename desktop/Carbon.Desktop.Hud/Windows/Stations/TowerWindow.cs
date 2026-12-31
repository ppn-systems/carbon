// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Tower;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Tower;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The Tower Keeper's challenge tower window (ADR-095).</summary>
public sealed class TowerWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly TowerModalWidget _widget = new();

    private readonly ITowerSession _tower;
    private readonly IWorldTerrainView _terrain;

    internal TowerWindow(HudSurface surface,
        ITowerSession tower, IWorldTerrainView terrain)
    {
        _surface = surface;
        _tower = tower;
        _terrain = terrain;
    }

    internal override bool TakesPointerOnly => true;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(in f, _surface.State.PointerDown);
    }

    internal override bool StaysOpen(IWorldSession session) => StationNpcReach.IsWithin(_terrain, this.NpcNetworkId);

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = TowerWindowLayout.Panel(width, height);
        return TowerWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => TowerWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        RectangleF panel = TowerWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        if (!panel.Contains(p.Mouse) || TowerWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            this.Registry.Close(this);
            return true;
        }

        TowerView view = _tower.View;
        switch (TowerModalWidget.HitTest(in view, in panel, p.Mouse, out byte floor))
        {
            case TowerClick.Enter:
                _ = _tower.TryEnter(this.NpcNetworkId, floor);
                break;
            case TowerClick.Claim:
                _ = _tower.TryClaimReward(this.NpcNetworkId, floor);
                break;
            case TowerClick.None:
            default:
                break;
        }

        return true;
    }

    /// <summary>Gets the network id of the Tower Keeper the window was opened at.</summary>
    public ulong NpcNetworkId { get; private set; }

    /// <summary>Closes every window and shows this one at <paramref name="npcNetworkId"/> without asking for progress.</summary>
    public void Show(ulong npcNetworkId)
    {
        this.Registry.CloseAll();
        this.NpcNetworkId = npcNetworkId;
        this.Registry.Open(this);
    }

    /// <summary>Opens the window at the Tower Keeper and asks the server for the player's progress.</summary>
    public void Open(ITowerSession tower, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(tower);
        this.Show(npcNetworkId);
        _ = tower.TryView(npcNetworkId);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        TowerView view = _tower.View;
        RectangleF panel = TowerWindowLayout.Panel(width, height);
        for (int i = 0; view.HasProgress && i < TowerRules.MilestoneCount; i++)
        {
            if (TowerRules.CanStartAt(TowerModalWidget.StartFloor(i), view.HighestFloor))
            {
                targets.Add(TowerWindowLayout.Start(in panel, i));
            }
        }

        for (int i = 0; view.HasProgress && i < TowerRules.MilestoneCount; i++)
        {
            if (TowerModalWidget.CanClaim(in view, i))
            {
                RectangleF row = TowerWindowLayout.Row(in panel, i);
                targets.Add(TowerWindowLayout.Claim(in row));
            }
        }

        targets.Add(TowerWindowLayout.Close(in panel));
    }
}
