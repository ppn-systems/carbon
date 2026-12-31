// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Farming.Plots;
using Carbon.Application.World.Props;
using Carbon.Application.World.Smelting;

namespace Carbon.Application.World.Sleep;

/// <summary>
/// One world's share of a night that was slept (ADR-200 D9): its clock goes to the morning, and each feature whose work is
/// time is told how much passed. What follows the real clock over days is not told.
/// </summary>
internal sealed class WorldNight(
    Lock gate,
    NightSky sky,
    NightBodies bodies,
    FurnaceRound furnaces,
    PropRegrowth regrowth,
    FieldNight? fields)
{
    public void Pass(PassedTime passed)
    {
        lock (gate)
        {
            sky.ToMorningLocked();
            bodies.PassLocked(passed);
            furnaces.PassLocked(passed.Ticks);
            regrowth.PassLocked((ulong)passed.Ticks);
            fields?.PassLocked(passed.Seconds);
        }
    }
}
