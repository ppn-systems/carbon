// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Commerce;
using Carbon.Contracts.Items.Forge;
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

    /// <summary>Queues an enchanting with the scroll; <see cref="WorldMutationOutcome.Revision"/> holds a packed <see cref="EnchantReceipt"/> after the next tick (ADR-017, ADR-052).</summary>
    ValueTask<WorldMutationOutcome> SubmitEnchantAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, ushort scrollItemId);

    /// <summary>Queues the removal of one enchant line; <see cref="WorldMutationOutcome.Revision"/> holds a packed <see cref="EnchantReceipt"/> after the next tick (ADR-017, ADR-052).</summary>
    ValueTask<WorldMutationOutcome> SubmitCleanseAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, ushort scrollItemId, byte lineIndex);

    /// <summary>Queues a new roll of one enchant line; <see cref="WorldMutationOutcome.Revision"/> holds a packed <see cref="EnchantReceipt"/> after the next tick (ADR-017, ADR-052).</summary>
    ValueTask<WorldMutationOutcome> SubmitRerollAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, ushort scrollItemId, byte lineIndex);

    /// <summary>Queues the setting of a gem into a socket (ADR-093).</summary>
    ValueTask<WorldMutationOutcome> SubmitSetGemAsync(ulong connectionId, ushort slotIndex, byte socketIndex, ushort gemSlotIndex);

    /// <summary>Queues the removal of a gem from a socket (ADR-093).</summary>
    ValueTask<WorldMutationOutcome> SubmitRemoveGemAsync(ulong connectionId, ushort slotIndex, byte socketIndex);

    /// <summary>Queues the cutting of a rough gem (ADR-093).</summary>
    ValueTask<WorldMutationOutcome> SubmitCutGemAsync(ulong connectionId, ushort slotIndex);

    /// <summary>Queues the combining of equal gems (ADR-099).</summary>
    ValueTask<WorldMutationOutcome> SubmitCombineGemsAsync(ulong connectionId, ushort slotIndex);
}
