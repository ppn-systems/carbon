// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Lava;

/// <summary>Where lava can lie, and the clock it burns by.</summary>
internal sealed record LavaGround(WorldTraits Traits, IWorldClock Clock, ushort TickRate, ChunkWorld2D ChunkWorld);
