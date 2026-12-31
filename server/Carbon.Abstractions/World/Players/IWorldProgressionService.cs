// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Players;

/// <summary>What a player asks of their own growth: points, skills and their bar.</summary>
public interface IWorldProgressionService
{
    /// <summary>
    /// Queues allocating unspent attribute points or skill mastery points for <paramref name="connectionId"/>; completes
    /// after the next tick (ADR-017).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitAllocateCharacterPointAsync(
        ulong connectionId,
        Contracts.Entities.Growth.PointAllocationKind kind,
        ushort targetId,
        ushort amount = 1);

    /// <summary>Queues the start of a skill's next rank at a skill master (ADR-080); completes after the next tick (ADR-017).</summary>
    ValueTask<WorldMutationOutcome> SubmitStartSkillTrainingAsync(ulong connectionId, ulong npcNetworkId, ushort skillId);

    /// <summary>Queues the finishing of the running training for Diamonds (ADR-080).</summary>
    ValueTask<WorldMutationOutcome> SubmitSkipSkillTrainingAsync(ulong connectionId, ulong npcNetworkId);

    /// <summary>Queues the cancelling of the running training (ADR-080).</summary>
    ValueTask<WorldMutationOutcome> SubmitCancelSkillTrainingAsync(ulong connectionId, ulong npcNetworkId);

    /// <summary>
    /// Queues assigning or clearing one of the 9 active HUD skill bar slots (ADR-048).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitEquipSkillAsync(ulong connectionId, byte slotIndex, ushort skillId);

    /// <summary>
    /// Queues resetting all allocated primary attributes to <c>0</c> and refunding 100% of spent Potential (<c>TN</c>)
    /// by consuming one attribute-reset consumable from the backpack (free in Creative Mode; ADR-081).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitCharacterRespecAsync(ulong connectionId);
}
