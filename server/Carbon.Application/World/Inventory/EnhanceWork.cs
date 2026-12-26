// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Economy.Enhancement;
using Carbon.Items.Catalog;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Inventory;

/// <summary>
/// One enhancement attempt at a forge (ADR-024), with the news of a great success or a broken item. Its rolls come from
/// the server's secret entropy and its own count of attempts (ADR-026).
/// </summary>
internal sealed class EnhanceWork(
    BagWorkRunner runner, CraftingVenueQuery venues, WorldTables tables, IWorldClock clock, IGameplayEntropy entropy,
    EnhancementNews news)
    : IBagWork, IWorldCommandHandler
{
    private ulong _attempts;
    private ForgeAttempt _attempt;

    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.UpgradeInventoryItem];

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => runner.Run(this, in command);

    /// <summary>
    /// Runs one forge enhancement attempt on the item in <paramref name="slotIndex"/> (ADR-024): requires a forge in reach,
    /// then <see cref="ForgeEnhancer"/> checks every cost, spends the gold fee, materials and the optional protection
    /// scroll exactly once, rolls and writes the outcome. Returns <see cref="OpStatus.Ok"/> once the attempt ran
    /// (<paramref name="attempt"/> tells the outcome; <paramref name="experience"/> is what a success earns), or the reason
    /// nothing was spent. <paramref name="rollSalt"/> (tests) is mixed into the roll stream when non-zero.
    /// </summary>
    public OpStatus UpgradeLocked(
        PlayerState state, ushort slotIndex, ushort protectionItemId, Vector2 position, uint rollSalt,
        out ForgeAttempt attempt, out uint experience)
    {
        ArgumentNullException.ThrowIfNull(state);
        attempt = ForgeAttempt.Rejected(OpStatus.Invalid);
        experience = 0U;
        if (!venues.IsNearForgeStation(position))
        {
            attempt = ForgeAttempt.Rejected(OpStatus.OutOfRange);
            return OpStatus.OutOfRange;
        }

        if (slotIndex >= state.Inventory.Capacity)
        {
            return OpStatus.Invalid;
        }

        ulong tick = clock.CurrentTick;
        ulong nonce = ++_attempts ^ ((ulong)rollSalt << 32);
        DeterministicRandom random = ForgeEnhancer.CreateRandom(entropy.KeyAt(tick), tick, state.Session.PlayerNetworkId, nonce);
        attempt = ForgeEnhancer.TryEnhance(tables.ItemRules, state.Wallet, state.Inventory, slotIndex, protectionItemId, ref random, tick);
        if (attempt.Status != OpStatus.Ok)
        {
            return attempt.Status;
        }

        if (attempt.Outcome == EnhancementOutcome.Success)
        {
            experience = (uint)(20 + (attempt.NewLevel * 5));
        }

        return OpStatus.Ok;
    }

    /// <inheritdoc/>
    public WorkDone DoLocked(PlayerState state, Vector2 position, in WorldCommand command)
    {
        ArgumentNullException.ThrowIfNull(state);
        ushort slotIndex = command.Arg0;
        OpStatus status = this.UpgradeLocked(
            state, slotIndex, command.Arg1, position, (uint)command.TileX, out ForgeAttempt attempt, out uint experience);
        if (status != OpStatus.Ok)
        {
            return WorkDone.Refuse(status);
        }

        _attempt = attempt;
        news.EarnedLocked(state, in attempt, experience);

        bool held = attempt.Outcome != EnhancementOutcome.NoChange &&
            (slotIndex >= PlayerInventoryLayout.BagLimit || slotIndex == state.Session.SelectedHotbarSlot);
        ForgeEnhancementReceipt receipt = new(
            attempt.Outcome, (ushort)attempt.ItemId, attempt.PreviousLevel, attempt.NewLevel, attempt.ProtectionConsumed);
        return new WorkDone(
            new WorldMutationOutcome(OpStatus.Ok, receipt.Pack()),
            new BagChange(Recomputes: true, SendsStats: true, TellsLevelUp: true, PurseChanged: attempt.GoldSpent > 0L, ShowsLook: held));
    }

    /// <inheritdoc/>
    public void MarkedLocked(PlayerState state, in WorldCommand command, in WorkDone done) => news.MarkedLocked(state, in _attempt);

    /// <inheritdoc/>
    public void ToldLocked(PlayerState state, in WorldCommand command, in WorkDone done) => news.AnnounceLocked(state, in _attempt);
}
