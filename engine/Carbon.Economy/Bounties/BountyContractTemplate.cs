// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Bounties;

namespace Carbon.Economy.Bounties;

/// <summary>
/// Server-side definition of a generated daily bounty contract slot (ADR-077).
/// </summary>
/// <param name="ObjectiveKind">Objective category for this slot.</param>
/// <param name="TargetId">Monster archetype id or item id, depending on <paramref name="ObjectiveKind"/>.</param>
/// <param name="RequiredCount">Required kill count.</param>
/// <param name="RewardGold">Gold coins granted when claimed.</param>
/// <param name="RewardItemId">Bonus reward item id (0 if none).</param>
/// <param name="RewardItemCount">Bonus reward item stack count.</param>
/// <param name="RewardDiamonds">Diamonds granted when claimed (ADR-080).</param>
/// <param name="TicketFallbackGold">Deterministic gold payout used when a ticket roll is claimed below <c>bounty.minTicketStage</c> (ADR-195).</param>
public readonly record struct BountyContractTemplate(
    BountyObjectiveKind ObjectiveKind,
    ushort TargetId,
    ushort RequiredCount,
    int RewardGold,
    ushort RewardItemId,
    ushort RewardItemCount,
    int RewardDiamonds = 0,
    int TicketFallbackGold = 0);
