// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Towers;

namespace Carbon.Application.World.Tower;

/// <summary>How a run stops holding its arena. Call under the tower world's lock.</summary>
internal sealed class TowerRunEnds(
    TowerRuns runs,
    TowerWaves waves,
    TowerReports reports,
    TowerClimbers climbers,
    PlayerRegistry players,
    ArenaWayHome wayHome)
{
    /// <summary>Frees the arena without a result.</summary>
    public void Release(TowerRun run)
    {
        waves.Clear(run.Arena);
        runs.Free(run);
    }

    /// <summary>Ends the run; a climber who is there is healed, told why and sent home.</summary>
    public void End(TowerRun run, TowerEndReason reason)
    {
        this.Release(run);
        if (run.ConnectionId == 0UL || !players.TryGetByConnection(run.ConnectionId, out PlayerState? state))
        {
            return;
        }

        climbers.Restore(state);
        reports.Ended(run, reason);
        _ = wayHome.SendOut(run.ConnectionId);
    }

    /// <summary>
    /// A climber moved out by a route that is not the run's own end (home recall, an admin move): the run is given up and
    /// its client told, so its run display does not stay behind.
    /// </summary>
    public void Abandon(TowerRun run)
    {
        if (run.ConnectionId != 0UL)
        {
            reports.Ended(run, TowerEndReason.Left);
        }

        this.Release(run);
    }
}
