// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;

namespace Carbon.Application.World.Players;

/// <summary>Moving out of the tower or a rift ends the run; only a disconnect keeps it for a while. Under the world lock.</summary>
internal sealed class ArenaAbandon(WorldTraits traits, ArenaGrounds arenas, TowerFates? tower, RiftService rift)
{
    /// <summary>Ends the run of a character who was moved out.</summary>
    public void LeaveRunLocked(ulong connectionId, Guid characterId)
    {
        // ADR-095: moving out of the tower ends the run.
        if (tower is not null)
        {
            arenas.Forget(connectionId);
            tower.AbandonTowerRunLocked(characterId);
        }

        // ADR-106 D7: likewise out of a rift, which is leaving the run.
        if (traits.IsRift)
        {
            arenas.Forget(connectionId);
            rift.AbandonRiftLocked(characterId);
        }
    }
}
