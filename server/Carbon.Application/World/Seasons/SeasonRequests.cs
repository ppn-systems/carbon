// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;

namespace Carbon.Application.World.Seasons;

/// <summary>What is asked of the season of one world: a player's trade and the administrator's switch.</summary>
internal sealed class SeasonRequests(FestivalExchange exchange, SeasonNow now, Lock gate, WorldCommandQueue commands) : IWorldSeasonService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.SeasonExchange, WorldCommandKind.SeasonSwitch];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonExchangeAsync(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
        commands.SubmitEntityCommandAsync(WorldCommandKind.SeasonExchange, connectionId, keeperNetworkId, itemId, quantity);

    /// <summary>Queues forcing a season for the next tick, or <see langword="null"/> to follow the calendar again.</summary>
    public ValueTask<WorldMutationOutcome> SubmitSeasonSwitchAsync(ulong connectionId, SeasonKind? season) =>
        commands.SubmitAsync(WorldCommandKind.SeasonSwitch, connectionId, arg0: season is { } forced ? (ushort)forced : SeasonNow.FollowsCalendar);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => new(
        command.Kind == WorldCommandKind.SeasonExchange ? this.Exchange(in command) : now.TrySwitch(command.Arg0),
        0);

    private OpStatus Exchange(in WorldCommand command)
    {
        lock (gate)
        {
            return exchange.TryExchangeLocked(
                command.ConnectionId, ((ulong)(uint)command.TileY << 32) | (uint)command.TileX, command.Arg0, command.Arg1);
        }
    }
}
