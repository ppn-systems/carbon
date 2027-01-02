// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>One sign as it runs. It is no thing of the world: it has no name, and nothing can aim at it.</summary>
/// <param name="Kind">What it is; <see cref="SignKind.None"/> while nothing runs.</param>
/// <param name="Place">Where in the world it comes from, in world units.</param>
/// <param name="Toward">The way it moves, a unit vector; zero for what stands still.</param>
/// <param name="Age">Seconds since it began.</param>
/// <param name="Seconds">How long it lasts.</param>
/// <param name="Number">Counts the signs, so that a new one is told from the one before; also varies its looks.</param>
public readonly record struct Sign(SignKind Kind, Vector2 Place, Vector2 Toward, float Age, float Seconds, uint Number);
