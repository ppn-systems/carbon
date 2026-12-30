// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Death;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Adventures.Towers;

namespace Carbon.Application.World.Tower;

/// <summary>What the rest of the tower world does to a climber's run. Call under the world lock.</summary>
internal sealed class TowerFates(TowerRuns runs, TowerRunEnds ends, TowerClimbers climbers) : ITowerAbandon, IArenaFalls
{
    /// <summary>ADR-095 D4: a climber never stays dead and loses nothing; the run is lost.</summary>
    public void FallLocked(PlayerState victim)
    {
        climbers.Restore(victim);
        victim.HasPendingAttack = false;
        if (runs.Find(victim.SourceCharacter.Id) is { PendingEnd: TowerEndReason.None, IsFarewell: false } run)
        {
            run.PendingEnd = TowerEndReason.Died;
        }
    }

    /// <summary>Whether the climber's run is won or over and they only wait to be moved: nothing hurts them any more.</summary>
    public bool IsLeavingTowerLocked(PlayerState victim) =>
        runs.Find(victim.SourceCharacter.Id) is not { } run || run.PendingEnd != TowerEndReason.None || run.IsFarewell;

    /// <summary>Gives up the run of a climber who is moved out by another route.</summary>
    public void AbandonTowerRunLocked(Guid characterId)
    {
        if (runs.Find(characterId) is { } run)
        {
            ends.Abandon(run);
        }
    }
}
