// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Maps.Generators;

namespace Carbon.Application.World.Bounties;

/// <summary>The boards' day as one world's clock has it (<see cref="BountyCalendar"/>).</summary>
internal sealed class BountyToday(IWorldClock clock, ushort tickRate)
{
    public int Day => BountyCalendar.Day(clock.CurrentTick, tickRate);
}
