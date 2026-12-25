// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Hosting;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Arenas;

/// <summary>
/// The one way back from an arena world: who is done there is taken to the sanctuary, and who was saved there without a
/// place left enters at the sanctuary.
/// </summary>
internal sealed class ArenaReturn
{
    private readonly IWorldJourneys _journeys;
    private readonly string _arenaWorldId;
    private readonly string _homeWorldId;
    private readonly Vector2 _homeSpawn;
    private readonly WorldTransferPurpose _purpose;
    private readonly Func<Guid, bool> _hasPlace;
    private readonly ILogger? _logger;

    public ArenaReturn(
        IWorldJourneys journeys,
        string arenaWorldId,
        string homeWorldId,
        Vector2 homeSpawn,
        WorldTransferPurpose purpose,
        Func<Guid, bool> hasPlace,
        ILogger? logger)
    {
        _journeys = journeys;
        _arenaWorldId = arenaWorldId;
        _homeWorldId = homeWorldId;
        _homeSpawn = homeSpawn;
        _purpose = purpose;
        _hasPlace = hasPlace;
        _logger = logger;
    }

    /// <summary>Sends a character saved in the arena home, unless their run still has their place.</summary>
    public CharacterRecord LeaveEnded(CharacterRecord character) =>
        !string.Equals(character.WorldId, _arenaWorldId, StringComparison.OrdinalIgnoreCase) || _hasPlace(character.Id)
            ? character
            : character with { WorldId = _homeWorldId, PositionX = _homeSpawn.X, PositionY = _homeSpawn.Y };

    /// <summary>Takes a player who is still in the arena home.</summary>
    public async Task ReturnAsync(ulong connectionId)
    {
        if (!string.Equals(_journeys.WorldIdOf(connectionId), _arenaWorldId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            _ = await _journeys
                .TravelAsync(new WorldJourney(connectionId, _homeWorldId, _purpose) { Destination = _homeSpawn })
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The player has arrived; only the save failed, and the next flush retries it.
            _logger?.LogWarning(ex, "Saving a player returned from world {WorldId} failed.", _arenaWorldId);
        }
    }
}
