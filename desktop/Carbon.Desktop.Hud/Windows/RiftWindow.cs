// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Rift;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The party rift window: the offer and the result (ADR-106).</summary>
public sealed class RiftWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly RiftModalWidget _widget = new();

    internal RiftWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Rift;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, f.World, _surface.State.RiftTier, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = RiftWindowLayout.Panel(width, height);
        return RiftWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => RiftWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        RectangleF panel = RiftWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        RiftView view = p.World.Rift;
        int tier = RiftModalWidget.ChosenTier(in view, _surface.State.RiftTier);
        switch (RiftModalWidget.HitTest(in view, in panel, p.Mouse, _surface.State.RiftTier))
        {
            case RiftWindowAction.Close:
                _surface.State.ShowRiftModal = false;
                break;
            case RiftWindowAction.TierDown:
                _surface.State.RiftTier = tier - 1;
                break;
            case RiftWindowAction.TierUp:
                _surface.State.RiftTier = tier + 1;
                break;
            case RiftWindowAction.Open:
                _ = p.Controller.TrySendRiftCommand(RiftAction.Open, _surface.State.RiftNpcNetworkId, (byte)tier);
                break;
            case RiftWindowAction.Agree:
                _ = p.Controller.TrySendRiftCommand(RiftAction.Agree, 0UL, 0);
                break;
            case RiftWindowAction.Decline:
                _ = p.Controller.TrySendRiftCommand(RiftAction.Decline, 0UL, 0);
                break;
            case RiftWindowAction.None:
            default:
                break;
        }

        return true;
    }

    /// <summary>Opens the window at the Rift Keeper and asks the server for the player's limits.</summary>
    public void Open(IGameplayController controller, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(controller);
        _surface.State.OpenRift(npcNetworkId);
        _ = controller.TrySendRiftCommand(RiftAction.Query, npcNetworkId, 0);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        RiftView view = world.Rift;
        RectangleF panel = RiftWindowLayout.Panel(width, height);
        if (view.Phase == RiftPhase.Offer)
        {
            if (RiftModalWidget.CanAgree(in view))
            {
                targets.Add(RiftWindowLayout.Agree(in panel));
            }

            targets.Add(RiftWindowLayout.Decline(in panel));
        }
        else if (view.Phase == RiftPhase.Ended)
        {
            targets.Add(RiftWindowLayout.Primary(in panel));
        }
        else if (view.HasProgress)
        {
            targets.Add(RiftWindowLayout.TierDown(in panel));
            targets.Add(RiftWindowLayout.TierUp(in panel));
            targets.Add(RiftWindowLayout.Primary(in panel));
        }

        targets.Add(RiftWindowLayout.Close(in panel));
    }
}
