// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;
using Carbon.Application.World.Seasons;
using Carbon.Application.World.Treasure;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Combat;

/// <summary>What a kill leaves besides its loot table. Call under the world lock.</summary>
internal sealed class KillSpoils(GroundLootService groundLoot, TreasureService treasure, SeasonService seasons, PetService pets)
{
    /// <summary>Puts an item on the ground.</summary>
    public void DropOnGround(Vector2 position, in ItemSlot item) => groundLoot.Spawn(position, in item);

    /// <summary>Rolls for a treasure map.</summary>
    public void TryDropTreasureMap(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position) =>
        treasure.TryDropTreasureMapLocked(attacker, attackerStage, in meta, monsterNetworkId, position);

    /// <summary>Rolls for a season token.</summary>
    public void TryDropSeasonToken(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position) =>
        seasons.TryDropTokenLocked(attacker, attackerStage, in meta, monsterNetworkId, position);

    /// <summary>Teaches the killer's following pet.</summary>
    public void GrowPet(PlayerState owner, int monsterLevel) => pets.GrowPetLocked(owner, monsterLevel);
}
