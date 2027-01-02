// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>One piece that stands in the loaded world.</summary>
/// <param name="Foot">The middle of the south edge of its tiles, in world units.</param>
/// <param name="Kind">Which piece it is.</param>
/// <param name="Look">Which of its looks it wears.</param>
/// <param name="Region">The land whose stone it is laid in.</param>
internal readonly record struct RuinStanding(Vector2 Foot, RuinPieceKind Kind, int Look, BiomeKind Region);
