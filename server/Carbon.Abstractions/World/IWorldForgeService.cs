// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Commerce;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Gems;
using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>What a player asks of the work on an item: the forge, repair, enchanting and sockets.</summary>
public interface IWorldForgeService
{
    /// <summary>
    /// Queues enhancing the weapon, tool or armor piece in <paramref name="slotIndex"/> (<c>+0..+10</c>); completes after
    /// the next tick (ADR-017), spending the protection scroll <paramref name="protectionItemId"/> when non-zero. On
    /// <see cref="Carbon.Contracts.Common.OpStatus.Ok"/> the revision is a packed <see cref="ForgeEnhancementReceipt"/> (ADR-024).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitUpgradeInventoryItemAsync(ulong connectionId, ushort slotIndex, ushort protectionItemId = 0);

    /// <summary>
    /// Queues repairing ONE item (ADR-028): <paramref name="steps"/> steps of the item in <paramref name="slotIndex"/>
    /// at <paramref name="venue"/>, for the materials and fee in <c>repair.json</c>. Completes after the next tick
    /// (ADR-017) with a packed <see cref="RepairReceipt"/> in <see cref="WorldMutationOutcome.Revision"/>.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue);

    /// <summary>
    /// Queues one Enchanting panel action at a forge (ADR-052): <paramref name="action"/> on the item in
    /// <paramref name="slotIndex"/> with the scroll <paramref name="scrollItemId"/> (and line <paramref name="lineIndex"/>
    /// for a cleanse or reroll). Completes after the next tick (ADR-017) with a packed <see cref="EnchantReceipt"/> in
    /// <see cref="WorldMutationOutcome.Revision"/>.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitEnchantItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex);

    /// <summary>
    /// Queues one socket action at a forge (ADR-093, ADR-099). Completes after the next tick (ADR-017).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitSocketItemAsync(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex);
}
