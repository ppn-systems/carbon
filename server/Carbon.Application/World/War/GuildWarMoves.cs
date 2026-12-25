// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Common;
using Carbon.Maps.War;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.War;

/// <summary>Takes the fighters of a guild war to the battlefield and back (ADR-097).</summary>
internal sealed class GuildWarMoves
{
    private readonly IWorldJourneys _journeys;
    private readonly WarfieldService _battlefield;
    private readonly IReadOnlyDictionary<string, WarfieldService> _lasting;
    private readonly string _battlefieldId;
    private readonly float _tileSize;
    private readonly ShutdownDoors _doors;
    private readonly ILogger? _logger;

    /// <summary>Initializes the moves of one battlefield.</summary>
    /// <param name="journeys">Moves the fighters.</param>
    /// <param name="battlefield">The wars of the battlefield world.</param>
    /// <param name="lasting">The wars' view of each world a fighter may leave from, by world id.</param>
    /// <param name="battlefieldId">The battlefield world.</param>
    /// <param name="tileSize">Tile size of the battlefield.</param>
    /// <param name="doors">A stopping server takes nobody to war.</param>
    /// <param name="logger">The log.</param>
    public GuildWarMoves(
        IWorldJourneys journeys,
        WarfieldService battlefield,
        IReadOnlyDictionary<string, WarfieldService> lasting,
        string battlefieldId,
        float tileSize,
        ShutdownDoors doors,
        ILogger? logger)
    {
        _journeys = journeys;
        _battlefield = battlefield;
        _lasting = lasting;
        _battlefieldId = battlefieldId;
        _tileSize = tileSize;
        _doors = doors;
        _logger = logger;
    }

    public async Task RunAsync(GuildWarMove move)
    {
        bool arrived = false;
        try
        {
            if (move.Home is { } home)
            {
                if (string.Equals(_journeys.WorldIdOf(move.ConnectionId), _battlefieldId, StringComparison.OrdinalIgnoreCase))
                {
                    _ = await _journeys.TravelAsync(
                        new WorldJourney(move.ConnectionId, home.WorldId, WorldTransferPurpose.War) { Destination = new Vector2(home.PositionX, home.PositionY) }).ConfigureAwait(false);
                }

                return;
            }

            if (this.CanGo(move.ConnectionId))
            {
                (int x, int y) = WarfieldLayout.GetCampTile(move.Arena, move.Side);
                Vector2 camp = new((x + 0.5f) * _tileSize, (y + 0.5f) * _tileSize);
                WorldTransferOutcome transfer = await _journeys.TravelAsync(
                    new WorldJourney(move.ConnectionId, _battlefieldId, WorldTransferPurpose.War) { Destination = camp, WarMatchId = move.MatchId }).ConfigureAwait(false);
                arrived = transfer.Status == OpStatus.Ok;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The player has moved or stayed; only the save failed, and the next flush retries it.
            _logger?.LogWarning(ex, "A guild war move of character {CharacterId} failed.", move.CharacterId);
        }
        finally
        {
            if (move.Home is null && !arrived)
            {
                _battlefield.WarArrivalFailed(move.MatchId, move.CharacterId, move.ConnectionId);
            }
        }
    }

    /// <summary>
    /// Whether a player can be taken to a war right now: only from the lasting worlds, so a tower run or another instance
    /// keeps its player.
    /// </summary>
    public bool CanGo(ulong connectionId) =>
        !_doors.IsClosed &&
        _lasting.TryGetValue(_journeys.WorldIdOf(connectionId), out WarfieldService? source) &&
        source.IsFreeForWar(connectionId);
}
