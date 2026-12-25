// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Settlements;

/// <summary>Where a post stands in a village that lacks its building.</summary>
/// <param name="X">Tiles from the settlement's centre.</param>
/// <param name="Y">Tiles from the settlement's centre.</param>
/// <param name="Patrol">How far the villager walks there.</param>
public readonly record struct PostFallback(int X, int Y, float Patrol);
