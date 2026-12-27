// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Rift;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The rift window: the keeper's page, the offer and the result (ADR-106, ADR-189).</summary>
public sealed class RiftWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly RiftModalWidget _widget = new();

    private uint? _prompt;

    internal RiftWindow(HudSurface surface) => _surface = surface;

    // ADR-106: an offer and a result bring the window up by themselves; a run or walking away from the keeper puts it away.
    // What the session counted before the world was first shown is old news.
    internal override void Sync(IWorldSession session, float dt)
    {
        RiftView rift = session.Rift.View;
        _prompt ??= rift.Prompt;
        if (rift.Prompt != _prompt)
        {
            _prompt = rift.Prompt;
            this.Show(0UL);
        }
        else if (this.IsOpen &&
                 (rift.Phase == RiftPhase.Run || (rift.Phase == RiftPhase.None && !StationNpcReach.IsWithin(session, this.NpcNetworkId))))
        {
            this.Registry.Close(this);
        }
    }

    internal override bool TakesPointerOnly => true;

    // Who would go, from the party the client knows: the button and the page follow it at once (ADR-189 D10).
    private void ReadCompany(IWorldReadModel world) =>
        _widget.Company.Read(_surface.State.Party, world.ActiveCharacterName, world.WorldId);

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        this.ReadCompany(f.World);
        _widget.Render(in f, this.Tier, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = RiftWindowLayout.Panel(width, height);
        return RiftWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => RiftWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        RectangleF panel = RiftWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        RiftView view = session.Rift.View;
        int tier = RiftModalWidget.ChosenTier(in view, this.Tier);
        this.ReadCompany(session);
        switch (RiftModalWidget.HitTest(in view, in panel, p.Mouse, this.Tier, _widget.Company.MayOpen))
        {
            case RiftWindowAction.Close:
                this.Registry.Close(this);
                break;
            case RiftWindowAction.TierDown:
                this.Tier = tier - 1;
                break;
            case RiftWindowAction.TierUp:
                this.Tier = tier + 1;
                break;
            case RiftWindowAction.Open:
                _ = session.Rift.TrySend(RiftAction.Open, this.NpcNetworkId, (byte)tier);
                break;
            case RiftWindowAction.Agree:
                _ = session.Rift.TrySend(RiftAction.Agree, 0UL, 0);
                break;
            case RiftWindowAction.Decline:
                _ = session.Rift.TrySend(RiftAction.Decline, 0UL, 0);
                break;
            case RiftWindowAction.None:
            default:
                break;
        }

        return true;
    }

    /// <summary>Gets the network id of the Rift Keeper the window was opened at (ADR-106); 0 when a prompt opened it.</summary>
    public ulong NpcNetworkId { get; private set; }

    /// <summary>Gets or sets the chosen tier; 0 for the highest the player may open.</summary>
    public int Tier { get; set; }

    /// <summary>Closes every window and shows this one without asking the server.</summary>
    public void Show(ulong npcNetworkId)
    {
        this.Registry.CloseAll();
        this.NpcNetworkId = npcNetworkId;
        this.Tier = 0;
        this.Registry.Open(this);
    }

    /// <summary>Opens the window at the Rift Keeper and asks the server for the player's limits.</summary>
    public void Open(IWorldReadModel world, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(world);
        this.Show(npcNetworkId);
        _ = world.Rift.TrySend(RiftAction.Query, npcNetworkId, 0);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        RiftView view = world.Rift.View;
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
            this.ReadCompany(world);
            if (_widget.Company.MayOpen)
            {
                targets.Add(RiftWindowLayout.Primary(in panel));
            }
        }

        targets.Add(RiftWindowLayout.Close(in panel));
    }
}
