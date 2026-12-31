// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce.Forge;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Inventory.Forge;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Enchanting;
using Carbon.Items.Catalog;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Enchanting;

/// <summary>
/// One action of the Enchanting panel at a forge (ADR-052). Its rolls come from the server's secret entropy and its own
/// count of attempts (ADR-026).
/// </summary>
internal sealed class EnchantWork(BagWorkRunner runner, CraftingVenueQuery venues, WorldTables tables, IWorldClock clock, IGameplayEntropy entropy)
    : IBagWork<NothingMore>, IWorldCommandHandler
{
    private ulong _attempts;

    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.EnchantItem];

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => runner.Run(this, in command);

    /// <summary>
    /// The answer is a packed <see cref="EnchantReceipt"/>; a refusal is <see cref="OpStatus.Conflict"/> (or
    /// <see cref="OpStatus.OutOfRange"/>) with the reason in the receipt.
    /// </summary>
    /// <inheritdoc/>
    public WorkDone<NothingMore> DoLocked(PlayerState state, Vector2 position, in WorldCommand command)
    {
        ArgumentNullException.ThrowIfNull(state);
        ushort slotIndex = command.Arg0;
        EnchantAttempt attempt = this.ApplyLocked(
            state, slotIndex, command.Arg1, (EnchantAction)(command.Arg2 & 0xFF), command.Arg3, (byte)((command.Arg2 >> 8) & 0xFF), position);
        if (!attempt.IsOk)
        {
            OpStatus refused = attempt.Error == EnchantError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Conflict;
            return new WorkDone<NothingMore>(new WorldMutationOutcome(refused, new EnchantReceipt(attempt.Error, 0, 0, 0).Pack()));
        }

        // Others see the glint of the held weapon (ADR-052), so an equipped or held item re-broadcasts the look.
        bool held = InventorySlotRules.IsHeldOrWorn(slotIndex, state.Session.SelectedHotbarSlot);
        return new WorkDone<NothingMore>(
            new WorldMutationOutcome(OpStatus.Ok, new EnchantReceipt(EnchantError.None, attempt.LineIndex, attempt.EnchantId, attempt.Rank).Pack()),
            new BagChange(Recomputes: true, SendsStats: true, PurseChanged: attempt.GoldSpent > 0L, ShowsLook: held));
    }

    // Requires a forge in reach, then Enchanter checks the scroll, the line cap, the pool and the gold, spends the gold and
    // the scroll exactly once and rolls. A refusal spends nothing.
    private EnchantAttempt ApplyLocked(
        PlayerState state, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex, Vector2 position)
    {
        if (!venues.IsNearForgeStation(position))
        {
            return EnchantAttempt.Refused(EnchantError.OutOfRange, action);
        }

        if (slotIndex >= state.Inventory.Capacity)
        {
            return EnchantAttempt.Refused(EnchantError.InvalidRequest, action);
        }

        ulong tick = clock.CurrentTick;
        DeterministicRandom random = Enchanter.CreateRandom(entropy.KeyAt(tick), tick, state.Session.PlayerNetworkId, ++_attempts);
        EnchantOrder order = new(slotIndex, ExpectedItemId: expectedItemId, action, ScrollItemId: scrollItemId, LineIndex: lineIndex);
        return Enchanter.TryApply(tables.ItemRules, state.Wallet, state.Inventory, in order, ref random, tick);
    }
}
