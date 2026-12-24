// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Tower;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Tower;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The Tower Keeper's challenge tower window (ADR-095).</summary>
public sealed class TowerWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly TowerModalWidget _widget = new();

    internal TowerWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Tower;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = TowerWindowLayout.Panel(width, height);
        return TowerWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => TowerWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        RectangleF panel = TowerWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        if (!panel.Contains(p.Mouse) || TowerWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            _surface.State.ShowTowerModal = false;
            return true;
        }

        TowerView view = p.World.Tower;
        TowerAction action = TowerModalWidget.HitTest(in view, in panel, p.Mouse, out byte floor);
        if (action != TowerAction.Query)
        {
            _ = p.Controller.TrySendTowerCommand(action, _surface.State.TowerNpcNetworkId, floor);
        }

        return true;
    }

    /// <summary>Opens the window at the Tower Keeper and asks the server for the player's progress.</summary>
    public void Open(IGameplayController controller, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(controller);
        _surface.State.OpenTower(npcNetworkId);
        _ = controller.TrySendTowerCommand(TowerAction.Query, npcNetworkId, 0);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        TowerView view = world.Tower;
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
