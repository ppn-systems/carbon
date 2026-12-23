// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Tower;

namespace Carbon.Desktop.Hud;

public sealed partial class HudInput
{
    /// <summary>Opens the Tower Keeper's window and asks the server for the player's progress (ADR-095).</summary>
    public void OpenTowerModal(IGameplayController controller, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(controller);
        _state.OpenTower(npcNetworkId);
        _ = controller.TrySendTowerCommand(TowerAction.Query, npcNetworkId, 0);
    }

    /// <summary>Handles a click while the tower window is open.</summary>
    public bool HandleTowerClick(IWorldReadModel world, IGameplayController controller, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_state.IsVisible || !_state.ShowTowerModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        Graphics.Batching.Common.RectangleF panel = TowerWindowLayout.Panel(viewportWidth, viewportHeight);
        if (!panel.Contains(mousePos) || TowerWindowLayout.Close(in panel).Contains(mousePos))
        {
            _state.ShowTowerModal = false;
            return true;
        }

        TowerView view = world.Tower;
        TowerAction action = TowerModalWidget.HitTest(in view, in panel, mousePos, out byte floor);
        if (action != TowerAction.Query)
        {
            _ = controller.TrySendTowerCommand(action, _state.TowerNpcNetworkId, floor);
        }

        return true;
    }

    /// <summary>Handles a click on the run display's Leave button; returns <see langword="true"/> when it took the click.</summary>
    public bool HandleTowerRunClick(IWorldReadModel world, IGameplayController controller, Vector2 mousePos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        (mousePos, viewportWidth) = this.ToCanvas(mousePos, viewportWidth);
        if (!_state.IsVisible || _state.HasActiveModal || !world.Tower.IsRunning || !TowerRunWidget.LeaveButton(viewportWidth).Contains(mousePos))
        {
            return false;
        }

        _ = controller.TrySendTowerCommand(TowerAction.Leave, 0UL, 0);
        return true;
    }
}
