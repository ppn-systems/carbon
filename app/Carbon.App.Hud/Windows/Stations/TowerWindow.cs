// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Activities.Tower;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Common.Labels;
using Carbon.App.Hud.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Tower;

namespace Carbon.App.Hud.Windows.Stations;

/// <summary>The Tower Keeper's challenge tower window (ADR-225).</summary>
public sealed class TowerWindow : InGameWindow
{
    private readonly HudSurface _surface;
    private readonly TowerModalWidget _widget;

    private readonly ITowerSession _tower;
    private readonly IWorldTerrainView _terrain;

    internal TowerWindow(HudSurface surface, ITowerSession tower, IWorldTerrainView terrain, IWorldInventoryView inventory, IWorldCombatView combat)
    {
        _widget = new TowerModalWidget(tower, inventory, combat, surface.Cards);
        _surface = surface;
        _tower = tower;
        _terrain = terrain;
    }

    internal override bool TakesPointerOnly => true;

    internal override void Render(in WindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(in f, _surface.State.PointerDown);
    }

    internal override bool StaysOpen() => StationNpcReach.IsWithin(_terrain, this.NpcNetworkId);

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = TowerWindowLayout.Panel(width, height);
        return TowerWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => TowerWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(in WindowInput p)
    {
        RectangleF panel = TowerWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        if (!panel.Contains(p.Mouse) || TowerWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            this.Registry.Close(this);
            return true;
        }

        TowerView view = _tower.View;
        _widget.Follow(in view);
        switch (_widget.HitTest(in view, in panel, p.Mouse, out int floor))
        {
            case TowerClick.Enter:
                _ = _tower.TryEnter(this.NpcNetworkId, (ushort)floor);
                break;
            case TowerClick.Claim:
                _ = _tower.TryClaimReward(this.NpcNetworkId);
                break;
            case TowerClick.Floor:
                _widget.Choose(floor);
                break;
            case TowerClick.Up:
                _widget.Choose(floor + 1);
                break;
            case TowerClick.Down:
                _widget.Choose(floor - 1);
                break;
            case TowerClick.None:
            default:
                break;
        }

        return true;
    }

    internal override bool HandleWheel(in WindowInput pointer, int notches)
    {
        _widget.Wheel(notches);
        return true;
    }

    /// <summary>Enter with nothing focused climbs, so one press goes on from the highest floor.</summary>
    internal override bool TryGetDefaultConfirm(int width, int height, out Vector2 point)
    {
        RectangleF panel = TowerWindowLayout.Panel(width, height);
        RectangleF climb = TowerWindowLayout.Climb(in panel);
        point = climb.Center;
        return _tower.View.HasProgress;
    }

    /// <summary>Gets the network id of the Tower Keeper the window was opened at.</summary>
    public ulong NpcNetworkId { get; private set; }

    /// <summary>Closes every window and shows this one at <paramref name="npcNetworkId"/> without asking for progress.</summary>
    public void Show(ulong npcNetworkId)
    {
        this.Registry.CloseAll();
        this.NpcNetworkId = npcNetworkId;
        _widget.Reset();
        this.Registry.Open(this);
    }

    /// <summary>Chooses a floor of the drawn tower (screenshot previews).</summary>
    public void Choose(int floor)
    {
        TowerView view = _tower.View;
        _widget.Follow(in view);
        _widget.Choose(floor);
    }

    /// <summary>Opens the window at the Tower Keeper and asks the server for the player's progress.</summary>
    public void Open(ITowerSession tower, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(tower);
        this.Show(npcNetworkId);
        _ = tower.TryView(npcNetworkId);
    }

    internal override void CollectFocus(FocusTargets targets, int width, int height)
    {
        TowerView view = _tower.View;
        RectangleF panel = TowerWindowLayout.Panel(width, height);
        if (view.HasProgress)
        {
            _widget.Follow(in view);
            if (TowerRules.CanStartAt(_widget.Chosen, view.HighestFloor))
            {
                targets.Add(TowerWindowLayout.Climb(in panel));
            }

            if (view.HasWaiting)
            {
                targets.Add(TowerWindowLayout.Claim(in panel));
            }

            targets.Add(TowerWindowLayout.Up(in panel));
            targets.Add(TowerWindowLayout.Down(in panel));
        }

        targets.Add(TowerWindowLayout.Close(in panel));
    }
}
