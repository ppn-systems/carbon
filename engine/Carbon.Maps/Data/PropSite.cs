// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Maps.Data;

/// <summary>Where a prop stands.</summary>
/// <param name="LocalTile">Its tile within the chunk [0..31].</param>
/// <param name="Position">Its ground base in world units.</param>
public readonly record struct PropSite((int X, int Y) LocalTile, Vector2 Position);
