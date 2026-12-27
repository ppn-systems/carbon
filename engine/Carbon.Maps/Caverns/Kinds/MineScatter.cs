// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>A prop and how often a kind of mine lays it on a floor tile.</summary>
/// <param name="Prop">The prop.</param>
/// <param name="Chance">Its share of the floor tiles.</param>
/// <param name="NearWall">Whether it lies only along the walls.</param>
public readonly record struct MineScatter(MapPropKind Prop, float Chance, bool NearWall);
