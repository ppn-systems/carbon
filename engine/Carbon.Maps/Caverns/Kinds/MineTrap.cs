// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>What a floor trap does (ADR-194 D6).</summary>
/// <param name="Prop">The trap.</param>
/// <param name="Status">Key of the status it gives.</param>
/// <param name="Seconds">How long the status lasts before wards.</param>
/// <param name="Damage">The share of the tier's trap damage it takes.</param>
public readonly record struct MineTrap(MapPropKind Prop, string Status, float Seconds, float Damage);
