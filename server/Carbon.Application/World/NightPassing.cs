// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Sleep;
using Carbon.Maps.Days;

namespace Carbon.Application.World;

/// <summary>
/// The one owner of a night slept (ADR-200 D10, ADR-203 D8): it says when the sleep of the host falls and breaks, and when
/// the night is due, tells every world once that this much time has passed. No tick is run for it. Call on the tick, under
/// no world lock.
/// </summary>
/// <param name="sleepers">Who lies abed, one of each world.</param>
/// <param name="nights">What passes a night, one of each world.</param>
/// <param name="playersOnline">How many play in the host, over all its worlds.</param>
/// <param name="tickRate">World ticks per second.</param>
internal sealed class NightPassing(Sleepers[] sleepers, WorldNight[] nights, Func<int> playersOnline, ushort tickRate)
{
    private int _ticksAbed;

    /// <summary>Makes the owner of the nights of these worlds.</summary>
    public static NightPassing Over(IReadOnlyList<AuthoritativeWorld> all, Func<int> playersOnline)
    {
        Sleepers[] sleepers = new Sleepers[all.Count];
        WorldNight[] nights = new WorldNight[all.Count];
        for (int i = 0; i < all.Count; i++)
        {
            sleepers[i] = all[i].Features.Sleepers;
            nights[i] = all[i].Features.NightSlept;
        }

        return new NightPassing(sleepers, nights, playersOnline, all[0].TickRate);
    }

    public void Step()
    {
        int players = playersOnline();
        bool together = players >= 2;
        NightCount count = default;
        for (int i = 0; i < sleepers.Length; i++)
        {
            sleepers[i].Count(together, ref count);
        }

        if (count.Dozing > 0)
        {
            _ticksAbed = 0;
            this.StepFalling(players, in count);
            return;
        }

        if (!SharedNightRules.IsEverybodyAbed(players, count.Abed))
        {
            _ticksAbed = 0;
            return;
        }

        if (SharedNightRules.IsDue(++_ticksAbed, tickRate))
        {
            _ticksAbed = 0;
            for (int i = 0; i < sleepers.Length; i++)
            {
                sleepers[i].DozeAll();
            }
        }
    }

    private void StepFalling(int players, in NightCount count)
    {
        if (count.IsDisturbed || !SharedNightRules.Holds(players, count.Abed))
        {
            for (int i = 0; i < sleepers.Length; i++)
            {
                sleepers[i].Break(players >= 2);
            }

            return;
        }

        for (int i = 0; i < sleepers.Length; i++)
        {
            if (!sleepers[i].TryGetDue(out float hour))
            {
                continue;
            }

            PassedTime passed = new(NightSleepRules.SecondsUntilWake(hour), tickRate);
            for (int k = 0; k < nights.Length; k++)
            {
                nights[k].Pass(passed);
            }

            for (int k = 0; k < sleepers.Length; k++)
            {
                sleepers[k].WakeAll();
            }

            return;
        }
    }
}
