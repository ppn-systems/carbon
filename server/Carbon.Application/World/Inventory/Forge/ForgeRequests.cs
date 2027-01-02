// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce.Forge;
using Carbon.Abstractions.World.Players;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Enhancement;
using Carbon.Economy.Gems;
using Carbon.Economy.Gems.Drilling;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Inventory.Forge;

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
    public async ValueTask<ForgeDrillOutcome> SubmitDrillSocketAsync(ulong connectionId, ushort slotIndex, byte attempts)
    {
        DrillSeriesReport report = new();
        WorldMutationOutcome outcome = await commands.SubmitReportedAsync(
            WorldCommandKind.DrillSocket, connectionId, slotIndex, attempts, 0, report).ConfigureAwait(false);
        return new ForgeDrillOutcome(outcome.Status, report);
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        commands.SubmitAsync(WorldCommandKind.RepairItem, connectionId, slotIndex, expectedItemId, steps, (ushort)venue);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEnchantAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, ushort scrollItemId) =>
        this.EnchantingAsync(connectionId, slotIndex, expectedItemId, EnchantAction.Enchant, scrollItemId, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCleanseAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, ushort scrollItemId, byte lineIndex) =>
        this.EnchantingAsync(connectionId, slotIndex, expectedItemId, EnchantAction.Cleanse, scrollItemId, lineIndex);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRerollAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, ushort scrollItemId, byte lineIndex) =>
        this.EnchantingAsync(connectionId, slotIndex, expectedItemId, EnchantAction.Reroll, scrollItemId, lineIndex);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSetGemAsync(ulong connectionId, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        this.SocketingAsync(connectionId, SocketAction.Insert, slotIndex, socketIndex, gemSlotIndex);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRemoveGemAsync(ulong connectionId, ushort slotIndex, byte socketIndex) =>
        this.SocketingAsync(connectionId, SocketAction.Remove, slotIndex, socketIndex, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCutGemAsync(ulong connectionId, ushort slotIndex) =>
        this.SocketingAsync(connectionId, SocketAction.Cut, slotIndex, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCombineGemsAsync(ulong connectionId, ushort slotIndex) =>
        this.SocketingAsync(connectionId, SocketAction.Combine, slotIndex, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCombineAllGemsAsync(ulong connectionId, GemKind kind) =>
        this.SocketingAsync(connectionId, SocketAction.CombineAll, 0, (byte)kind, 0);

    // How the world's own command holds the work; the tick reads it back.
    private ValueTask<WorldMutationOutcome> EnchantingAsync(
        ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        commands.SubmitAsync(WorldCommandKind.EnchantItem, connectionId, slotIndex, expectedItemId, (byte)action | (lineIndex << 8), scrollItemId);

    private ValueTask<WorldMutationOutcome> SocketingAsync(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        commands.SubmitAsync(WorldCommandKind.SocketItem, connectionId, slotIndex, gemSlotIndex, (byte)action | (socketIndex << 8));
}
