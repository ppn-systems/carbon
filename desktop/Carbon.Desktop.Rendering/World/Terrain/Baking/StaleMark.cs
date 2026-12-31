// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Baking;

/// <summary>Why and since when a chunk's mesh is out of date.</summary>
/// <param name="OwnTile">A tile of the chunk itself changed, not only one of a neighbour.</param>
/// <param name="Since">The clock's timestamp of the first change the mesh does not show.</param>
internal readonly record struct StaleMark(bool OwnTile, long Since);
