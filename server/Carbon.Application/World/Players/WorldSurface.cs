// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players;

/// <summary>The numbers a client needs to build the same world: told to a player as they enter.</summary>
internal readonly record struct WorldSurface(ulong Seed, float TileSize, float Frequency, ushort TickRate);
