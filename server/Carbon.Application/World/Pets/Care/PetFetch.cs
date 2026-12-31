// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Creatures.Pets;

namespace Carbon.Application.World.Pets.Care;

/// <summary>A fetching pet picks up what lies near and belongs to its owner (ADR-104 D4). Call under the world lock.</summary>
internal sealed class PetFetch
{
    private const int QueryBuffer = 32;

    private readonly List<LocatedDrop> _near = new(QueryBuffer);
    private readonly GroundLootBook _book;
    private readonly GroundLootPickupService _pickup;
    private readonly IWorldClock _clock;
    private readonly float _tileSize;
    private readonly float _entityRadius;

    public PetFetch(GroundLootBook book, GroundLootPickupService pickup, IWorldClock clock, float tileSize, float entityRadius)
    {
        _book = book;
        _pickup = pickup;
        _clock = clock;
        _tileSize = tileSize;
        _entityRadius = entityRadius;
    }

    public void FetchLocked(PlayerState owner, Vector2 ownerPosition)
    {
        float radius = PetHabits.FetchTiles * _tileSize;
        float reach = radius + _entityRadius;
        ulong now = _clock.CurrentTick;
        _book.Near(ownerPosition, radius, QueryBuffer, _near);
        for (int i = 0; i < _near.Count; i++)
        {
            if (_near[i].Drop.IsFetchableBy(owner.Session.CharacterId, now))
            {
                _ = _pickup.TryPickup(owner, _near[i].NetworkId, reach);
            }
        }
    }
}
