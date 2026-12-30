// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Economy.Vault;

namespace Carbon.Abstractions.Social.Vault;

/// <summary>What one <c>GuildVaultChangedEvent</c> packet says (ADR-085 D9). <see cref="SlotCount"/> 0 carries no vault.</summary>
/// <param name="Result">Outcome.</param>
/// <param name="Action">Request answered.</param>
/// <param name="Level">Guild level.</param>
/// <param name="SlotCount">Slots at this level.</param>
/// <param name="Donated">Total gold given.</param>
/// <param name="LevelGold">Total at which this level started.</param>
/// <param name="NextLevelGold">Total at which the next level starts; 0 at the highest.</param>
/// <param name="WithdrawalsLeft">Recipient's withdrawals left today; 255 unlimited.</param>
/// <param name="Slots">Occupied slots.</param>
public sealed record GuildVaultView(
    GuildVaultResult Result,
    GuildVaultAction Action,
    byte Level,
    byte SlotCount,
    long Donated,
    long LevelGold,
    long NextLevelGold,
    byte WithdrawalsLeft,
    IReadOnlyList<GuildVaultSlotRecord> Slots);
