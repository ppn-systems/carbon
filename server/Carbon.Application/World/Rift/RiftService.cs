// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Rift.Runs;

namespace Carbon.Application.World.Rift;

/// <summary>
/// The rifts' tick (ADR-106): every started run takes its step. Only the rift world has one; offers are made and
/// answered in the world directory, and a run's members are fixed when it starts.
/// </summary>
internal sealed class RiftService(RiftRuns runs, RiftCensus census, RiftRunStep step, WorldTables tables, WorldTicks ticks)
{
    public void StepRiftLocked()
    {
        if (!census.Take(ticks.IsEvery(1)) || tables.Rift is not { } table)
        {
            return;
        }

        // Backwards: a step can end its run.
        for (int i = runs.Count - 1; i >= 0; i--)
        {
            if (runs.At(i) is { IsStarted: true } run)
            {
                step.Step(run, table, ticks);
            }
        }
    }
}
