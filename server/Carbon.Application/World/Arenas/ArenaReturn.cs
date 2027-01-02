// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World.Core.Spatial;
using Carbon.Contracts.Common;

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

    public ArenaReturn(
        IWorldJourneys journeys,
        string arenaWorldId,
        string homeWorldId,
        Vector2 homeSpawn,
        WorldTransferPurpose purpose,
        Func<Guid, bool> hasPlace)
    {
        _journeys = journeys;
        _arenaWorldId = arenaWorldId;
        _homeWorldId = homeWorldId;
        _homeSpawn = homeSpawn;
        _purpose = purpose;
        _hasPlace = hasPlace;
    }

    /// <summary>Sends a character saved in the arena home, unless their run still has their place.</summary>
    public CharacterRecord LeaveEnded(CharacterRecord character) =>
        !string.Equals(character.WorldId, _arenaWorldId, StringComparison.OrdinalIgnoreCase) || _hasPlace(character.Id)
            ? character
            : character with { WorldId = _homeWorldId, PositionX = _homeSpawn.X, PositionY = _homeSpawn.Y };

    /// <summary>Takes a player who is still in the arena home.</summary>
    /// <returns><see cref="OpStatus.Ok"/> when they went, or were no longer there; else why the journey did not take them.</returns>
    public async Task<OpStatus> ReturnAsync(ulong connectionId)
    {
        if (!string.Equals(_journeys.WorldIdOf(connectionId), _arenaWorldId, StringComparison.OrdinalIgnoreCase))
        {
            return OpStatus.Ok;
        }

        WorldTransferOutcome transfer = await _journeys
            .TravelAsync(new WorldJourney(connectionId, _homeWorldId, _purpose) { Destination = _homeSpawn })
            .ConfigureAwait(false);
        return transfer.Status;
    }
}
