// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Items.Smelting;

namespace Carbon.Abstractions.World.Commerce;

/// <summary>
/// Furnace smelting (ADR-053): opening a furnace window and moving items between the bag and the furnace slots. Each
/// request is queued and runs on the next world tick (ADR-017); the furnace state the request leaves goes to the
/// requester (and every other player watching that furnace) as a <c>FurnaceChangedEvent</c>.
/// </summary>
public interface IWorldSmeltingService
{
    /// <summary>Queues opening (watching) or closing the furnace on a tile.</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the furnace.</param>
    /// <param name="tileY">World tile Y of the furnace.</param>
    /// <param name="open"><see langword="true"/> to open, <see langword="false"/> to close.</param>
    /// <returns>The outcome; <c>NotFound</c> without a furnace there, <c>OutOfRange</c> beyond station reach.</returns>
    ValueTask<WorldMutationOutcome> SubmitFurnaceOpenAsync(ulong connectionId, int tileX, int tileY, bool open);

    /// <summary>Queues moving items between the bag and a furnace slot.</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the furnace.</param>
    /// <param name="tileY">World tile Y of the furnace.</param>
    /// <param name="slot">The furnace slot.</param>
    /// <param name="take"><see langword="true"/> to take into the bag, <see langword="false"/> to put from the bag.</param>
    /// <param name="bagSlot">The bag slot to put from.</param>
    /// <param name="quantity">Units to move; 0 moves the whole stack.</param>
    /// <param name="expectedItemId">Item id the client saw in the source slot.</param>
    /// <returns>The outcome; <c>Conflict</c> when the slot does not take that item or holds another one.</returns>
    ValueTask<WorldMutationOutcome> SubmitFurnaceTransferAsync(
        ulong connectionId,
        int tileX,
        int tileY,
        FurnaceSlot slot,
        bool take,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId);
}
