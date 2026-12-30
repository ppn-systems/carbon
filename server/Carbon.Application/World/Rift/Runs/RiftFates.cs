// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Death;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>What a fall does to a member's run (ADR-106 D3). Call under the rift world's lock.</summary>
internal sealed class RiftFates(RiftRuns runs, RiftBodies bodies, WorldTables tables, WorldTicks ticks) : IArenaFalls
{
    /// <summary>A fallen member loses nothing but time, and stands up where the party fights.</summary>
    public void FallLocked(PlayerState victim)
    {
        RiftMember? member = runs.FindMember(victim.SourceCharacter.Id, out RiftRun? run);
        if (member is null || !run!.IsStarted || run.Stage == RiftStage.Farewell || member.IsLeaving || tables.Rift is not { } table)
        {
            bodies.Heal(victim);
            return;
        }

        member.RespawnTick = ticks.Now + ticks.Of(table.RespawnSeconds);
        run.Penalize(ticks.Of(table.DeathPenaltySeconds), ticks.Now);
        bodies.LayDown(victim);
    }
}
