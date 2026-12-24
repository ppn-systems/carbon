// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Spawning;

/// <summary>What is around a monster.</summary>
/// <param name="NearestSq">Squared distance to the nearest player.</param>
/// <param name="Near">Whether a player is close enough to see or be noticed by it.</param>
/// <param name="Surplus">Whether every player it counts for has more than the world total leaves them.</param>
internal readonly record struct Surroundings(float NearestSq, bool Near, bool Surplus);
