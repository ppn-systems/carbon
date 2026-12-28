// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Vitals;
using Carbon.AI.Components;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Days;
using Carbon.Maps.Days;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Sleep;

/// <summary>Looks around a player for what decides whether the night can be slept (ADR-200 D5). Call under the world lock.</summary>
/// <param name="simulation">The bodies of the world.</param>
/// <param name="environment">The hour and the night events.</param>
/// <param name="clock">The tick.</param>
/// <param name="tickRate">World ticks per second.</param>
/// <param name="isSingleplayer">Whether the host runs a local world; a server offers nobody a night.</param>
/// <param name="isUnderground">Whether this world is a mine or a rift, where nobody sleeps a night away with others.</param>
/// <param name="playersOnline">How many play in the host, over all its worlds.</param>
internal sealed class SleepSurroundings(
    WorldSimulation simulation,
    WorldEnvironmentState environment,
    IWorldClock clock,
    ushort tickRate,
    bool isSingleplayer,
    bool isUnderground,
    Func<int> playersOnline)
{
    /// <summary>Gets the hour of the world.</summary>
    public float Hour => environment.ComputeTimeOfDayHours(clock.CurrentTick, tickRate);

    /// <summary>Gets whether the player lies in a bed.</summary>
    public static bool IsInBed(PlayerState state) => state.RestMode is RestMode.Sleeping or RestMode.SleepingComfortable;

    /// <summary>Gets whether nobody else is in the host: then the night is asked for, and never passes by itself.</summary>
    public bool IsAlone => playersOnline() <= 1;

    /// <summary>
    /// Gets whether the player's night can be slept, or the first reason why not; nothing outside a bed or by day. Whether
    /// others are about is not asked here.
    /// </summary>
    public NightSleepState MayOf(PlayerState state) => !isSingleplayer || !IsInBed(state) || state.IsDead
        ? NightSleepState.None
        : NightSleepRules.OfferOf(new SleepCircumstances(
            LiesInBed: true,
            this.Hour,
            IsBloodMoon: environment.ActiveNightEvent != Carbon.Contracts.Maps.Environment.NightEventKind.None,
            environment.IsTimeFrozen,
            this.IsHunted(state)));

    /// <summary>Gets whether the player counts as asleep: abed with nothing against it, and with others not underground.</summary>
    /// <param name="state">The player.</param>
    /// <param name="together">Whether two or more play.</param>
    public bool IsAbed(PlayerState state, bool together) =>
        !(together && isUnderground) && this.MayOf(state) == NightSleepState.Offered;

    /// <summary>Gets whether a monster is after the player.</summary>
    public bool IsHunted(PlayerState state)
    {
        ReadOnlySpan<int> monsters = simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        for (int i = 0; i < monsters.Length; i++)
        {
            Entity monster = simulation.Entities.GetEntity(monsters[i]);
            if (simulation.Entities.GetComponent<AiBrainComponent>(monster).TargetEntity == state.Entity)
            {
                return true;
            }
        }

        return false;
    }
}
