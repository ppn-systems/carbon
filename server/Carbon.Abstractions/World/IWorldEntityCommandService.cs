// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World;

/// <summary>
/// Role-segregated real-time player movement, combat/skill input, and ground loot pickup command sink (ISP).
/// </summary>
public interface IWorldEntityCommandService
{
    /// <summary>Gets the duel requests (ADR-084).</summary>
    IWorldDuelService Duels { get; }

    /// <summary>Enqueues a client movement input command for the next fixed simulation tick.</summary>
    void EnqueueMoveInput(ulong connectionId, uint clientTick, Vector2 direction, bool sprint, bool jump = false);

    /// <summary>Enqueues a client combat swing, skill activation, or consumable action onto the next fixed tick.</summary>
    OpStatus EnqueueAttackInput(ulong connectionId, ulong targetNetworkId, Vector2 aimWorldPosition, byte abilitySlot);

    /// <summary>Enqueues an explicit pickup attempt for a nearby ground loot entity.</summary>
    OpStatus EnqueuePickupLoot(ulong connectionId, ulong lootNetworkId);

    /// <summary>
    /// Queues allocating unspent attribute points or skill mastery points for <paramref name="connectionId"/>; completes
    /// after the next tick (ADR-017).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitAllocateCharacterPointAsync(
        ulong connectionId,
        Contracts.Entities.PointAllocationKind kind,
        ushort targetId,
        ushort amount = 1);

    /// <summary>
    /// Queues starting, skipping with Diamonds, or cancelling timed skill training at a Skill Master NPC (ADR-080).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitSkillTrainingAsync(
        ulong connectionId,
        ulong npcNetworkId,
        ushort skillId,
        Contracts.Entities.SkillTrainingOp operation) =>
        ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Invalid, 0));

    /// <summary>
    /// Queues assigning or clearing one of the 9 active HUD skill bar slots (ADR-048).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitEquipSkillAsync(ulong connectionId, byte slotIndex, ushort skillId) =>
        ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Invalid, 0));

    /// <summary>
    /// Queues a request to start resting (sleeping in a bed within reach, otherwise sitting) or to stand the player
    /// up (ADR-018). It runs on the next fixed tick (ADR-017).
    /// </summary>
    /// <param name="connectionId">Requesting connection.</param>
    /// <param name="rest"><see langword="true"/> to rest, <see langword="false"/> to stand up.</param>
    /// <returns>The outcome: <see cref="OpStatus.Ok"/>, or <see cref="OpStatus.Forbidden"/> when not in the world or dead.</returns>
    ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(ulong connectionId, bool rest);

    /// <summary>
    /// Queues a dead player's respawn request (ADR-031) at either the sanctuary or in-place with a diamond.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, Carbon.Contracts.Entities.RespawnMode mode = Carbon.Contracts.Entities.RespawnMode.Sanctuary);

    /// <summary>
    /// Queues toggling Creative Mode flight and no-clip locomotion (ADR-078); rejected with
    /// <see cref="OpStatus.Forbidden"/> unless the player is in Creative Mode.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitCreativeFlightAsync(ulong connectionId, bool isFlying) =>
        ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Forbidden, 0));

    /// <summary>
    /// Queues resetting all allocated primary attributes to <c>0</c> and refunding 100% of spent Potential (<c>TN</c>)
    /// by consuming one attribute-reset consumable from the backpack (free in Creative Mode; ADR-081).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitCharacterRespecAsync(ulong connectionId) =>
        ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Invalid, 0));

    /// <summary>Summons, dismisses, feeds or releases a pet on the world tick (ADR-104).</summary>
    ValueTask<WorldMutationOutcome> SubmitPetCommandAsync(ulong connectionId, Carbon.Contracts.Entities.PetAction action, byte slot, byte bagSlot);
}
