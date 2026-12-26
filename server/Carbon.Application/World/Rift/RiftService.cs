// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Hosting;

namespace Carbon.Application.World.Rift;

/// <summary>
/// Party rifts' tick (ADR-106): every started run takes its step. Only the rift world has one; offers are made and
/// answered in the world directory, and a run's members are fixed when it starts.
/// </summary>
internal sealed class RiftService(RiftRuns runs, RiftCensus census, RiftRunStep step, WorldTables tables, ArenaTicks ticks)
{
    public void StepRiftLocked()
    {
        if (!census.Take(ticks.IsEvery(1)) || tables.Economy?.Rift is not { } table)
        {
            return;
        }

        for (int zone = 0; zone < runs.Count; zone++)
        {
            if (runs[zone] is { IsStarted: true } run)
            {
                step.Step(run, table, ticks);
            }
        }
    }
}
