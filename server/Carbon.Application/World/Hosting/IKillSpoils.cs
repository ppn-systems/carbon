// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Hosting;

/// <summary>What a kill leaves besides its loot table. Call under the world lock.</summary>
internal interface IKillSpoils
{
    /// <summary>Puts an item on the ground.</summary>
    void DropOnGround(Vector2 position, in ItemSlot item);

    /// <summary>Rolls for a treasure map.</summary>
    void TryDropTreasureMap(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position);

    /// <summary>Rolls for a season token.</summary>
    void TryDropSeasonToken(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position);

    /// <summary>Teaches the killer's following pet.</summary>
    void GrowPet(PlayerState owner, int monsterLevel);
}
