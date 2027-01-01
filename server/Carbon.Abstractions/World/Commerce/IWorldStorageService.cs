// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Items.Storage;

namespace Carbon.Abstractions.World.Commerce;

/// <summary>
/// Storage chests (ADR-072): opening a chest window and moving items between the bag and chest slots. Each request is
/// queued and runs on the next world tick (ADR-017); the chest state the request leaves goes to the requester (and
/// every other player watching that chest) as a <c>ChestChangedEvent</c>.
/// </summary>
public interface IWorldStorageService
{
    /// <summary>Queues opening (watching) or closing the chest on a tile.</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the chest.</param>
    /// <param name="tileY">World tile Y of the chest.</param>
    /// <param name="open"><see langword="true"/> to open, <see langword="false"/> to close.</param>
    /// <returns>The outcome; <c>NotFound</c> without a chest there, <c>OutOfRange</c> beyond station reach, <c>Forbidden</c> without permission.</returns>
    ValueTask<WorldMutationOutcome> SubmitChestOpenAsync(ulong connectionId, int tileX, int tileY, bool open);

    /// <summary>Queues moving bag stacks into the chests in reach that already hold the item (ADR-123).</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="excludedSlots">Bit <c>n</c> set keeps inventory slot <c>n</c>.</param>
    /// <returns>The outcome; <c>Forbidden</c> while the bag is locked.</returns>
    ValueTask<WorldMutationOutcome> SubmitQuickStackAsync(ulong connectionId, ulong excludedSlots);

    /// <summary>Queues starting or stopping the totals pushes of the chests in reach (ADR-123).</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="purpose"><see langword="true"/> to start.</param>
    /// <returns>The outcome.</returns>
    ValueTask<WorldMutationOutcome> SubmitStorageWatchAsync(ulong connectionId, StorageWatchPurpose purpose);

    /// <summary>Queues moving items between the bag and a chest slot.</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the chest.</param>
    /// <param name="tileY">World tile Y of the chest.</param>
    /// <param name="chestSlot">Zero-based chest slot index (<c>0..17</c>), or <see cref="byte.MaxValue"/> to auto-place on put.</param>
    /// <param name="transfer">What moves, and which way.</param>
    /// <returns>The outcome; <c>Conflict</c> when the chest or bag has no space or holds a different item.</returns>
    ValueTask<WorldMutationOutcome> SubmitChestTransferAsync(
        ulong connectionId,
        int tileX,
        int tileY,
        byte chestSlot,
        SlotTransfer transfer);
}
