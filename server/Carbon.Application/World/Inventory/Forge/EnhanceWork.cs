// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Enhancement;
using Carbon.Economy.Series;
using Carbon.Items.Catalog;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Inventory.Forge;

/// <summary>
/// A series of enhancement attempts at a forge (ADR-024, ADR-197), with the news of a great success or a broken item. Its
/// rolls come from the server's secret entropy and its own count of attempts (ADR-026).
/// </summary>
internal sealed class EnhanceWork(
    BagWorkRunner runner, CraftingVenueQuery venues, WorldTables tables, IWorldClock clock, IGameplayEntropy entropy,
    EnhancementNews news)
    : IBagWork<ForgeSeriesDone>, IWorldCommandHandler
{
    private ulong _attempts;

    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.UpgradeInventoryItem];

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => runner.Run(this, in command);

    /// <summary>
    /// Runs the series <paramref name="order"/> asks for (ADR-197): requires a forge in reach, then
    /// <see cref="ForgeSeries"/> checks every cost, spends it, rolls and writes each outcome. Returns
    /// <see cref="OpStatus.Ok"/> once an attempt ran (<paramref name="report"/> tells what the series did), or the reason
    /// nothing was spent.
    /// </summary>
    public OpStatus UpgradeLocked(PlayerState state, in ForgeSeriesOrder order, Vector2 position, ForgeSeriesReport report)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!venues.IsNearForgeStation(position))
        {
            return OpStatus.OutOfRange;
        }

        ulong tick = clock.CurrentTick;
        Holdings holdings = new(state.Wallet, state.Inventory);
        SeriesActor actor = new(OwnerId: state.Session.PlayerNetworkId, Tick: tick);
        return ForgeSeries.Run(tables.ItemRules, in holdings, in order, entropy.KeyAt(tick), in actor, ref _attempts, report);
    }

    /// <inheritdoc/>
    public WorkDone<ForgeSeriesDone> DoLocked(PlayerState state, Vector2 position, in WorldCommand command)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (command.Payload is not ForgeSeriesReport report)
        {
            return WorkDone<ForgeSeriesDone>.Refuse(OpStatus.Invalid);
        }

        ushort slotIndex = command.Arg0;
        ForgeSeriesOrder order = new(slotIndex, command.Arg1, command.Arg2);
        OpStatus status = this.UpgradeLocked(state, in order, position, report);
        if (status != OpStatus.Ok)
        {
            return WorkDone<ForgeSeriesDone>.Refuse(status);
        }

        news.EarnedLocked(state, report);

        bool changed = report.Stop == SeriesStop.Broken || report.LevelAfter != report.LevelBefore;
        bool held = changed && InventorySlotRules.IsHeldOrWorn(slotIndex, state.Session.SelectedHotbarSlot);
        return new WorkDone<ForgeSeriesDone>(
            new WorldMutationOutcome(OpStatus.Ok, 0U),
            new BagChange(Recomputes: true, SendsStats: true, TellsLevelUp: true, PurseChanged: report.GoldSpent > 0L, ShowsLook: held),
            new ForgeSeriesDone(report));
    }

    /// <inheritdoc/>
    public void MarkedLocked(PlayerState state, in WorldCommand command, in ForgeSeriesDone result) => news.MarkedLocked(state, result.Report);

    /// <inheritdoc/>
    public void ToldLocked(PlayerState state, in WorldCommand command, in ForgeSeriesDone result) => news.AnnounceLocked(state, result.Report);
}
