// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Storage;

/// <summary>One chest found in reach.</summary>
internal readonly record struct ReachedChest(int DistanceSquared, int TileX, int TileY);
