// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Vault;

/// <summary>A guild's level for the gold it was given (ADR-085 D1).</summary>
/// <param name="Level">1-based level.</param>
/// <param name="Slots">Vault slots at this level.</param>
/// <param name="LevelGold">Total gold at which this level started.</param>
/// <param name="NextLevelGold">Total gold at which the next level starts; 0 at the highest level.</param>
public readonly record struct GuildVaultProgress(byte Level, byte Slots, long LevelGold, long NextLevelGold);
