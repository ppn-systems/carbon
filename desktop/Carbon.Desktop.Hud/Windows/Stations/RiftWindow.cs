// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The rift window: the keeper's page, the offer and the result (ADR-106, ADR-189).</summary>
public sealed class RiftWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly RiftModalWidget _widget = new();

    private uint? _prompt;

    private readonly IRiftSession _rift;
    private readonly ICharacterProfile _profile;
    private readonly IWorldTerrainView _terrain;

    internal RiftWindow(HudSurface surface,
        IRiftSession rift, ICharacterProfile profile, IWorldTerrainView terrain)
    {
        _surface = surface;
        _rift = rift;
        _profile = profile;
        _terrain = terrain;
    }

    // ADR-106: an offer and a result bring the window up by themselves; a run or walking away from the keeper puts it away.
    // What the session counted before the world was first shown is old news.
    internal override void Sync(IWorldSession session, float dt)
    {
        RiftView rift = _rift.View;
        _prompt ??= rift.Prompt;
        if (rift.Prompt != _prompt)
        {
            _prompt = rift.Prompt;
            this.Show(0UL);
        }
        else if (this.IsOpen &&
                 (rift.Phase == RiftPhase.Run || (rift.Phase == RiftPhase.None && !StationNpcReach.IsWithin(_terrain, this.NpcNetworkId))))
        {
            this.Registry.Close(this);
        }
    }

    internal override bool TakesPointerOnly => true;

    // Who would go, from the party the client knows: the button and the page follow it at once (ADR-189 D10).
    private void ReadWhoGoes() =>
        _widget.ReadWhoGoes(_surface.State.Party, _profile.ActiveCharacterName, _terrain.WorldId);

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        this.ReadWhoGoes();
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
        RiftView view = _rift.View;
        int tier = RiftModalWidget.ChosenTier(in view, this.Tier);
        this.ReadWhoGoes();
        switch (RiftModalWidget.HitTest(in view, in panel, p.Mouse, this.Tier, _widget.MayOpen))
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
                _ = _rift.TryOpen(this.NpcNetworkId, (byte)tier);
                break;
            case RiftWindowAction.Agree:
                _ = _rift.TryAnswer(accept: true);
                break;
            case RiftWindowAction.Decline:
                _ = _rift.TryAnswer(accept: false);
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
    public void Open(IRiftSession rift, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(rift);
        this.Show(npcNetworkId);
        _ = rift.TryView(npcNetworkId);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        RiftView view = _rift.View;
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
            this.ReadWhoGoes();
            if (_widget.MayOpen)
            {
                targets.Add(RiftWindowLayout.Primary(in panel));
            }
        }

        targets.Add(RiftWindowLayout.Close(in panel));
    }
}
