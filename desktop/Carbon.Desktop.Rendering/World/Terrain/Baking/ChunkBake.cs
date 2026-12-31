// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Baking;

/// <summary>One chunk to bake now.</summary>
/// <param name="Key">The chunk's packed key.</param>
/// <param name="Reason">Why it is baked.</param>
internal readonly record struct ChunkBake(long Key, ChunkBakeReason Reason);
