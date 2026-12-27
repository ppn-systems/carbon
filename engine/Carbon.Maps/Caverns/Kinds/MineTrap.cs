// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>What a floor trap does (ADR-194 D6).</summary>
/// <param name="Prop">The trap.</param>
/// <param name="Status">Key of the status it gives.</param>
/// <param name="Seconds">How long the status lasts before wards.</param>
/// <param name="Damage">The share of the tier's trap damage it takes.</param>
public readonly record struct MineTrap(MapPropKind Prop, string Status, float Seconds, float Damage);

/// <summary>A prop and how often a kind of mine lays it on a floor tile.</summary>
/// <param name="Prop">The prop.</param>
/// <param name="Chance">Its share of the floor tiles.</param>
/// <param name="NearWall">Whether it lies only along the walls.</param>
public readonly record struct MineScatter(MapPropKind Prop, float Chance, bool NearWall);
