// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World.Building;

/// <summary>What a player asks of creative mode.</summary>
public interface IWorldCreativeService
{
    /// <summary>Puts an item of the catalog into the bag (ADR-078).</summary>
    ValueTask<WorldMutationOutcome> SubmitCreativeAddAsync(ulong connectionId, ushort itemId, ushort quantity);

    /// <summary>Puts a stack into one slot, or empties it.</summary>
    ValueTask<WorldMutationOutcome> SubmitCreativeSetSlotAsync(ulong connectionId, ushort itemId, ushort quantity, ushort targetSlot);

    /// <summary>Empties the backpack.</summary>
    ValueTask<WorldMutationOutcome> SubmitCreativeClearAsync(ulong connectionId);

    /// <summary>
    /// Queues toggling Creative Mode flight and no-clip locomotion (ADR-078); rejected with
    /// <see cref="OpStatus.Forbidden"/> unless the player is in Creative Mode.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitCreativeFlightAsync(ulong connectionId, bool isFlying);
}
