// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Inventory.Forge;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Economy.Gems.Drilling;
using Carbon.Economy.Series;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Sockets;

/// <summary>
/// A series of attempts at drilling a socket at a forge (ADR-197). Its rolls come from the server's secret entropy and its
/// own count of attempts (ADR-026). The frame does not show the look: a socket changes nothing others see.
/// </summary>
internal sealed class DrillWork(
    BagWorkRunner runner, CraftingVenueQuery venues, WorldTables tables, IWorldClock clock, IGameplayEntropy entropy)
    : IBagWork<bool>, IWorldCommandHandler
{
    private ulong _attempts;

    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.DrillSocket];

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => runner.Run(this, in command);

    /// <inheritdoc/>
    public WorkDone<bool> DoLocked(PlayerState state, Vector2 position, in WorldCommand command)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (command.Payload is not DrillSeriesReport report)
        {
            return WorkDone<bool>.Refuse(OpStatus.Invalid);
        }

        if (!venues.IsNearForgeStation(position))
        {
            return WorkDone<bool>.Refuse(OpStatus.OutOfRange);
        }

        ulong tick = clock.CurrentTick;
        DrillSeriesOrder order = new(command.Arg0, command.Arg1);
        Holdings holdings = new(state.Wallet, state.Inventory);
        SeriesActor actor = new(OwnerId: state.Session.PlayerNetworkId, Tick: tick);
        OpStatus status = DrillSeries.Run(tables.ItemRules, in holdings, in order, entropy.KeyAt(tick), in actor, ref _attempts, report);
        return status != OpStatus.Ok
            ? WorkDone<bool>.Refuse(status)
            : new WorkDone<bool>(
                new WorldMutationOutcome(OpStatus.Ok, 0U),
                new BagChange(Recomputes: true, SendsStats: true, PurseChanged: report.GoldSpent > 0L),
                report.Opened);
    }
}
