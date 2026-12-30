// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Players.Ports;
using Carbon.Creatures;

namespace Carbon.Application.World.Weather;

/// <summary>Night and blood moon: what the monsters are told, and what is announced as changed. Call under the world lock.</summary>
internal sealed class NightState(
    WorldEnvironmentState environment,
    IWorldClock clock,
    ushort tickRate,
    CreatureSystems creatures,
    WorldLifecycleEventBuffer lifecycleEvents,
    string worldId,
    Func<bool> hasObserver) : INightHours
{
    /// <summary>Gets whether it is night, as the monsters see it.</summary>
    public bool IsNight => creatures.Spawner.IsNight;

    /// <summary>Hands the hour and the moon to the monsters and records a change of day, night or moon.</summary>
    public void StepLocked() => this.HandOver(hasObserver());

    /// <summary>Takes up the night of a world that was left: it began before, so nothing is announced.</summary>
    public void ResumeLocked() => this.HandOver(announce: false);

    private void HandOver(bool announce)
    {
        bool isBloodMoonActive = environment.IsBloodMoon;
        creatures.Spawner.TimeOfDayHours = environment.ComputeTimeOfDayHours(clock.CurrentTick, tickRate);
        creatures.Spawner.IsBloodMoon = isBloodMoonActive;
        creatures.Ai.IsNight = creatures.Spawner.IsNight;
        creatures.Ai.NightAggroBonusMultiplier = isBloodMoonActive
            ? creatures.Spawner.BloodMoon.AggroMultiplierBonus
            : 1f;
        lifecycleEvents.RecordTimeTransitions(worldId, this.IsNight, isBloodMoonActive, announce);
    }
}
