// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Seasons;
using Carbon.Application.World.Treasure;

namespace Carbon.Application.World.Combat;

/// <summary>What a kill leaves besides its loot table. Call under the world lock.</summary>
internal sealed class KillSpoils(TreasureService treasure, SeasonService seasons)
{
    /// <summary>Rolls for a treasure map.</summary>
    public void TryDropTreasureMap(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position) =>
        treasure.TryDropTreasureMapLocked(attacker, attackerStage, in meta, monsterNetworkId, position);

    /// <summary>Rolls for a season token.</summary>
    public void TryDropSeasonToken(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position) =>
        seasons.TryDropTokenLocked(attacker, attackerStage, in meta, monsterNetworkId, position);
}
