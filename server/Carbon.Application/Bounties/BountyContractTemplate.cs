// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Application.Bounties;

/// <summary>
/// Server-side definition of a generated daily bounty contract slot (ADR-077).
/// </summary>
/// <param name="ObjectiveKind">Objective category for this slot.</param>
/// <param name="TargetId">Monster archetype id or item id, depending on <paramref name="ObjectiveKind"/>.</param>
/// <param name="RequiredCount">Required kill count or item delivery quantity.</param>
/// <param name="RewardGold">Gold coins granted when claimed.</param>
/// <param name="RewardXp">Experience points granted when claimed.</param>
/// <param name="RewardItemId">Bonus reward item id (0 if none).</param>
/// <param name="RewardItemCount">Bonus reward item stack count.</param>
public readonly record struct BountyContractTemplate(
    BountyObjectiveKind ObjectiveKind,
    ushort TargetId,
    ushort RequiredCount,
    int RewardGold,
    int RewardXp,
    ushort RewardItemId,
    ushort RewardItemCount);
