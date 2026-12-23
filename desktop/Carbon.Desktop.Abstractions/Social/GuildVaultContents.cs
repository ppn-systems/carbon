// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>The guild vault as the server last pushed it (ADR-085), immutable.</summary>
/// <param name="Level">Guild level.</param>
/// <param name="SlotCount">Vault slots open at this level.</param>
/// <param name="Donated">Gold the guild has been given in total.</param>
/// <param name="LevelGold">Total at which this level started.</param>
/// <param name="NextLevelGold">Total at which the next level starts; 0 at the highest level.</param>
/// <param name="WithdrawalsLeft">Stacks the player may still take today; 255 means unlimited.</param>
/// <param name="Slots">All vault slots; those past <paramref name="SlotCount"/> are locked and empty.</param>
/// <param name="Log">Newest lines first.</param>
public sealed record GuildVaultContents(
    int Level,
    int SlotCount,
    long Donated,
    long LevelGold,
    long NextLevelGold,
    int WithdrawalsLeft,
    ItemSlot[] Slots,
    IReadOnlyList<GuildVaultLine> Log);
