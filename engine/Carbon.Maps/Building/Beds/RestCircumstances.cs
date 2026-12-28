// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Beds;

/// <summary>Where a player is and what carries them as they would rest.</summary>
/// <param name="GeneratorKind">The terrain generator of the world (ADR-050).</param>
/// <param name="Swimming">Whether the player swims.</param>
/// <param name="Aboard">Whether the player is aboard a boat.</param>
/// <param name="Riding">Whether the player rides.</param>
/// <param name="Flying">Whether the player flies.</param>
public readonly record struct RestCircumstances(string GeneratorKind, bool Swimming, bool Aboard, bool Riding, bool Flying);
