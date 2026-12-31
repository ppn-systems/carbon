// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Composition;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Gameplay.Rifts;

/// <summary>
/// Screenshot automation of party rifts (<c>CARBON_RIFT</c>, <c>CARBON_RIFT_SHOT</c>): real requests only, the ones a
/// player would send by clicking.
/// </summary>
/// <param name="terrain">Who stands near, and whether the hero is in the world.</param>
/// <param name="rift">The rifts.</param>
/// <param name="npcs">What an NPC does.</param>
/// <param name="hud">HUD whose rift window the leader opens.</param>
/// <param name="options">What the client does by itself.</param>
internal sealed class RiftAutomation(IWorldTerrainView terrain, IRiftSession rift, INpcCapabilityLookup npcs, HudOverlayRenderer hud, AutomationOptions options)
{
    private readonly IWorldTerrainView _terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
    private readonly IRiftSession _rift = rift ?? throw new ArgumentNullException(nameof(rift));
    private readonly INpcCapabilityLookup _npcs = npcs ?? throw new ArgumentNullException(nameof(npcs));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly AutomationOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private int _nextFrame;
    private int _seenFrame;

    /// <summary>Sends what the mode calls for, at most once a second or two.</summary>
    public void Step(int frame)
    {
        if (_options.RiftAuto is not { } mode || frame < _nextFrame || !_terrain.IsReady)
        {
            return;
        }

        RiftView rift = _rift.View;
        bool alone = _options.PartyAuto is null;

        // A rift for one does not start by opening it: a capture that wants a run agrees as well.
        bool agrees = mode == "agree" || (mode == "open" && alone && _options.RiftCapture is not "offer");
        if (agrees && rift.Phase == RiftPhase.Offer && (rift.AgreedMask & (1 << rift.SelfIndex)) == 0)
        {
            _nextFrame = frame + 60;
            _ = _rift.TryAnswer(accept: true);
        }
        else if (mode is "open" or "look" && rift.Phase == RiftPhase.None && (alone || _hud.State.Party is { Members.Count: > 1 }))
        {
            // A moment after the party forms, so both have arrived.
            _nextFrame = frame + 180;
            ulong keeper = this.FindKeeper();
            if (keeper == 0UL)
            {
                _nextFrame = frame + 30;
                return;
            }

            if (!rift.HasProgress || (mode == "look" && !_hud.RiftWindow.IsOpen))
            {
                _hud.RiftWindow.Open(_rift, keeper);
            }
            else if (mode == "open")
            {
                _ = _rift.TryOpen(keeper, 1);
            }
        }
    }

    /// <summary>Whether a capture should still wait for the moment it wants.</summary>
    public bool IsCaptureWaiting(int frame)
    {
        if (_options.RiftCapture is not { } shot || frame >= 6000)
        {
            return false;
        }

        RiftView rift = _rift.View;
        bool there = shot switch
        {
            "keeper" => rift is { Phase: RiftPhase.None, HasProgress: true } && _hud.RiftWindow.IsOpen,
            "offer" => rift.Phase == RiftPhase.Offer,
            "room" => rift.IsRunning && rift.MonstersLeft > 0,
            "boss" => rift.IsRunning && rift.Room >= 4 && rift.MonstersLeft > 0,
            "farewell" => rift.IsRunning && rift.Room >= 4 && rift.MonstersLeft == 0,
            _ => rift.Phase == RiftPhase.Ended,
        };
        _seenFrame = !there ? 0 : _seenFrame == 0 ? frame : _seenFrame;

        // A second or so for the world and the windows to settle; less in a room, before the monsters have closed in, and
        // after the boss, whose farewell is over in four seconds.
        int settle = shot switch { "room" => 30, "farewell" => 20, _ => 75 };
        return _seenFrame == 0 || frame < _seenFrame + settle;
    }

    private ulong FindKeeper()
    {
        IReadOnlyList<RemoteEntityView> remotes = _terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].Kind == EntityKind.Npc && (_npcs.GetNpcCapabilities(remotes[i].ArchetypeId) & NpcCapabilities.Rift) != 0)
            {
                return remotes[i].NetworkId;
            }
        }

        return 0UL;
    }
}
