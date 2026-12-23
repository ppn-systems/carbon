// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Rift;

namespace Carbon.Desktop.Hud;

public sealed partial class HudInput
{
    /// <summary>Opens the rift window at the Rift Keeper and asks the server for the player's limits (ADR-106).</summary>
    public void OpenRiftModal(IGameplayController controller, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(controller);
        _state.OpenRift(npcNetworkId);
        _ = controller.TrySendRiftCommand(RiftAction.Query, npcNetworkId, 0);
    }

    /// <summary>Handles a click while the rift window is open.</summary>
    public bool HandleRiftClick(IWorldReadModel world, IGameplayController controller, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_state.IsVisible || !_state.ShowRiftModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        Graphics.Batching.Common.RectangleF panel = RiftWindowLayout.Panel(viewportWidth, viewportHeight);
        RiftView view = world.Rift;
        int tier = RiftModalWidget.ChosenTier(in view, _state.RiftTier);
        switch (RiftModalWidget.HitTest(in view, in panel, mousePos, _state.RiftTier))
        {
            case RiftWindowAction.Close:
                _state.ShowRiftModal = false;
                break;
            case RiftWindowAction.TierDown:
                _state.RiftTier = tier - 1;
                break;
            case RiftWindowAction.TierUp:
                _state.RiftTier = tier + 1;
                break;
            case RiftWindowAction.Open:
                _ = controller.TrySendRiftCommand(RiftAction.Open, _state.RiftNpcNetworkId, (byte)tier);
                break;
            case RiftWindowAction.Agree:
                _ = controller.TrySendRiftCommand(RiftAction.Agree, 0UL, 0);
                break;
            case RiftWindowAction.Decline:
                _ = controller.TrySendRiftCommand(RiftAction.Decline, 0UL, 0);
                break;
            case RiftWindowAction.None:
            default:
                break;
        }

        return true;
    }

    /// <summary>Handles a click on the rift run's Leave button; returns <see langword="true"/> when it took the click.</summary>
    public bool HandleRiftRunClick(IWorldReadModel world, IGameplayController controller, Vector2 mousePos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        (mousePos, viewportWidth) = this.ToCanvas(mousePos, viewportWidth);
        if (!_state.IsVisible || _state.HasActiveModal || !world.Rift.IsRunning || !RiftRunWidget.LeaveButton(viewportWidth).Contains(mousePos))
        {
            return false;
        }

        _ = controller.TrySendRiftCommand(RiftAction.Leave, 0UL, 0);
        return true;
    }
}
