// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>
/// Language-neutral snapshot of a single daily bounty contract slot (ADR-077).
/// </summary>
/// <param name="SlotIndex">Zero-based board slot index (<c>0..3</c>).</param>
/// <param name="ObjectiveKind">Contract objective category.</param>
/// <param name="State">Character's current state for this slot.</param>
/// <param name="TargetId">Monster archetype id or item id, depending on <paramref name="ObjectiveKind"/>.</param>
/// <param name="RequiredCount">Required kills or delivered item count.</param>
/// <param name="CurrentCount">Current kill or delivery progress.</param>
/// <param name="RewardGold">Gold coins granted on claim.</param>
/// <param name="RewardXp">Experience points granted on claim.</param>
/// <param name="RewardItemId">Bonus reward item id (0 if none).</param>
/// <param name="RewardItemCount">Bonus reward item stack count.</param>
public readonly record struct BountyContractEntry(
    byte SlotIndex,
    BountyObjectiveKind ObjectiveKind,
    BountySlotState State,
    ushort TargetId,
    ushort RequiredCount,
    ushort CurrentCount,
    int RewardGold,
    int RewardXp,
    ushort RewardItemId,
    ushort RewardItemCount);
