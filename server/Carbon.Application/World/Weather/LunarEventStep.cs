// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Creatures;

namespace Carbon.Application.World.Weather;

/// <summary>Moves the moon's events on, and tells everyone when the sky changed. Call under the world lock.</summary>
internal sealed class LunarEventStep(
    WorldEnvironmentState environment,
    IWorldClock clock,
    ushort tickRate,
    bool isOverworld,
    CreatureSystems creatures,
    GameplayEntropy entropy,
    EnvironmentBroadcast broadcast)
{
    /// <summary>Runs the lunar schedule of this tick.</summary>
    public void StepLocked()
    {
        environment.StepLunarEvents(
            clock.CurrentTick,
            tickRate,
            isOverworld,
            creatures.Spawner.BloodMoon,
            entropy,
            out bool changed);
        if (changed)
        {
            WorldEnvironmentSnapshot snapshot = environment.Snapshot(clock.CurrentTick);
            broadcast.QueueLocked(in snapshot);
        }
    }
}
