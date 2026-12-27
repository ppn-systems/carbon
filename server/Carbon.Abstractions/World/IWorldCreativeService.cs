// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>What a player asks of creative mode.</summary>
public interface IWorldCreativeService
{
    /// <summary>
    /// Queues a Creative Mode catalog spawn, direct slot set, or backpack clear (ADR-078); rejected with
    /// <see cref="Carbon.Contracts.Common.OpStatus.Forbidden"/> unless the player is in Creative Mode.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitCreativeSpawnItemAsync(
        ulong connectionId,
        ushort itemId,
        ushort quantity,
        ushort targetSlot,
        Carbon.Contracts.Items.Creative.CreativeInventoryOp operation);

    /// <summary>
    /// Queues toggling Creative Mode flight and no-clip locomotion (ADR-078); rejected with
    /// <see cref="OpStatus.Forbidden"/> unless the player is in Creative Mode.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitCreativeFlightAsync(ulong connectionId, bool isFlying);
}
