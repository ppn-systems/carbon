// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Enhancement;
using System.Threading.Tasks;

namespace Carbon.Application.World.Inventory;

/// <summary>What a player asks of the work on one item. Each request is queued for the tick, and rolls happen there.</summary>
internal sealed class ForgeRequests(WorldCommandQueue commands) : IWorldForgeService
{
    /// <inheritdoc/>
    public async ValueTask<ForgeSeriesOutcome> SubmitUpgradeInventoryItemAsync(
        ulong connectionId, ushort slotIndex, ushort protectionItemId, byte attempts)
    {
        ForgeSeriesReport report = new();
        WorldMutationOutcome outcome = await commands.SubmitReportedAsync(
            WorldCommandKind.UpgradeInventoryItem, connectionId, slotIndex, protectionItemId, attempts, report).ConfigureAwait(false);
        return new ForgeSeriesOutcome(outcome.Status, report);
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        commands.SubmitAsync(WorldCommandKind.RepairItem, connectionId, slotIndex, expectedItemId, steps, (ushort)venue);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEnchantItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        commands.SubmitAsync(WorldCommandKind.EnchantItem, connectionId, slotIndex, expectedItemId, (byte)action | (lineIndex << 8), scrollItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSocketItemAsync(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        commands.SubmitAsync(WorldCommandKind.SocketItem, connectionId, slotIndex, gemSlotIndex, (byte)action | (socketIndex << 8));
}
