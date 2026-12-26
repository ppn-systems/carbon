// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Definitions;

/// <summary>What the catalog keeps beside the definition of one monster.</summary>
/// <param name="FirstProfile">Its first attack in the flat profile table.</param>
/// <param name="ProfileCount">How many attacks it has.</param>
/// <param name="EliteVariant">Index of its elite variant, or -1.</param>
/// <param name="PackId">1-based pack id; 0 when it is solitary.</param>
internal readonly record struct MonsterRow(ushort FirstProfile, byte ProfileCount, int EliteVariant, ushort PackId);
