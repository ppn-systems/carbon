// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Desktop.Abstractions.World.Bounties;

/// <summary>
/// Client-side read-only snapshot of a single daily bounty contract slot (ADR-077).
/// </summary>
/// <param name="SlotIndex">Zero-based board slot index (<c>0..3</c>).</param>
/// <param name="ObjectiveKind">Contract objective category.</param>
/// <param name="State">Character's current state for this slot.</param>
/// <param name="TargetId">Monster archetype id or item id.</param>
/// <param name="RequiredCount">Required kills or delivered item count.</param>
/// <param name="CurrentCount">Current kill or delivery progress.</param>
/// <param name="RewardGold">Gold reward granted on claim.</param>
/// <param name="RewardXp">Experience reward granted on claim.</param>
/// <param name="RewardItemId">Bonus reward item id (0 if none).</param>
/// <param name="RewardItemCount">Bonus reward item stack count.</param>
public sealed record BountyContractView(
    byte SlotIndex,
    BountyObjectiveKind ObjectiveKind,
    BountySlotState State,
    ushort TargetId,
    ushort RequiredCount,
    ushort CurrentCount,
    int RewardGold,
    int RewardXp,
    ushort RewardItemId,
    ushort RewardItemCount)
{
    /// <summary>Gets a value indicating whether the contract is ready to claim.</summary>
    public bool IsReadyToClaim => this.State == BountySlotState.Completed;
}
