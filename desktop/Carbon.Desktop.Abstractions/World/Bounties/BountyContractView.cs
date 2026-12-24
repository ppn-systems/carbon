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
/// <param name="RewardGold">Gold paid for a claimed slot; the most an open slot can pay this character.</param>
/// <param name="RewardPotential">Power and Potential reward granted on claim (ADR-080).</param>
/// <param name="RewardItemId">Bonus reward item id (0 if none).</param>
/// <param name="RewardItemCount">Bonus reward item stack count.</param>
/// <param name="RewardDiamonds">Diamond reward granted on claim (ADR-080).</param>
public sealed record BountyContractView(
    byte SlotIndex,
    BountyObjectiveKind ObjectiveKind,
    BountySlotState State,
    ushort TargetId,
    ushort RequiredCount,
    ushort CurrentCount,
    int RewardGold,
    ulong RewardPotential,
    ushort RewardItemId,
    ushort RewardItemCount,
    int RewardDiamonds = 0)
{
    /// <summary>Gets a value indicating whether the contract is ready to claim.</summary>
    public bool IsReadyToClaim => this.State == BountySlotState.Completed;

    /// <summary>Gets the contract's rank tier.</summary>
    public BountyTier Tier => BountyTierCatalog.ForSlot(this.SlotIndex).Tier;

    /// <summary>Gets the contract's tier specification (count range, gold range, bonus rewards).</summary>
    public BountyTierSpec TierSpec => BountyTierCatalog.ForSlot(this.SlotIndex);
}
