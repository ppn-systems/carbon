// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;

namespace Carbon.Application.World.Springs;

/// <summary>The clock a soak is counted on, and how many ticks it has to the second.</summary>
internal readonly record struct SoakClock(IWorldClock Clock, ushort TickRate);
