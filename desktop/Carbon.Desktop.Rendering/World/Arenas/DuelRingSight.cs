// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>What a frame knows of a running duel's ring.</summary>
/// <param name="Centre">Centre in world units, as the server said.</param>
/// <param name="Radius">Radius in world units, as the server said.</param>
/// <param name="TileSize">World units of one tile.</param>
/// <param name="Drawn">How much of the line is laid, 0 to 1: it grows through the countdown.</param>
/// <param name="Own">Where the local fighter stands.</param>
/// <param name="Other">Where the opponent stands, or <see langword="null"/> while out of view.</param>
public readonly record struct DuelRingSight(Vector2 Centre, float Radius, float TileSize, float Drawn, Vector2 Own, Vector2? Other);
