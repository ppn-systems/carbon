// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;

namespace Carbon.Application.World.Fishing;

/// <summary>The world clock and its rate, which time a line's bite, window and contest.</summary>
internal readonly record struct LineClock(IWorldClock Clock, ushort TickRate);
