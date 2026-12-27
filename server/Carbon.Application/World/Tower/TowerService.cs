// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Economy.Tower;

namespace Carbon.Application.World.Tower;

/// <summary>The challenge tower's tick (ADR-095): every started run takes its step. Only the tower world has one.</summary>
internal sealed class TowerService(TowerRuns runs, TowerCensus census, TowerRunStep step, WorldTables tables)
{
    public void StepTowerLocked()
    {
        TowerTable? table = tables.Tower;
        if (!census.Take() || table is null)
        {
            return;
        }

        for (int arena = 0; arena < runs.Count; arena++)
        {
            if (runs[arena] is { Phase: not TowerPhase.None } run)
            {
                step.Step(run, table);
            }
        }
    }
}
