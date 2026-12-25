// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Creatures.Pets;

namespace Carbon.Application.World.Pets;

/// <summary>A fetching pet picks up what lies near and belongs to its owner (ADR-104 D4). Call under the world lock.</summary>
internal sealed class PetFetch
{
    private readonly List<ulong> _scratch = new(8);
    private readonly GroundLootService _groundLoot;
    private readonly GroundLootPickupService _pickup;
    private readonly float _tileSize;
    private readonly float _entityRadius;

    public PetFetch(GroundLootService groundLoot, GroundLootPickupService pickup, float tileSize, float entityRadius)
    {
        _groundLoot = groundLoot;
        _pickup = pickup;
        _tileSize = tileSize;
        _entityRadius = entityRadius;
    }

    public void FetchLocked(PlayerState owner, Vector2 ownerPosition)
    {
        float radius = PetHabits.FetchTiles * _tileSize;
        float reach = radius + _entityRadius;
        _groundLoot.CollectOwnedWithin(owner.Session.CharacterId, ownerPosition, radius, _scratch);
        for (int i = 0; i < _scratch.Count; i++)
        {
            _ = _pickup.TryPickup(owner, _scratch[i], reach * reach);
        }
    }
}
