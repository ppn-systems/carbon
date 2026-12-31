// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Application.World.Seasons;
using Carbon.Application.World.Treasure.Maps;

namespace Carbon.Application.World.Combat.Kills;

/// <summary>What a kill leaves besides its loot table. Call under the world lock.</summary>
internal sealed class KillSpoils(WornPieceDrop wornPiece, MapSources maps, TokenDrop tokens)
{
    /// <summary>Rolls for a worn piece, a treasure map and a season token, in this order.</summary>
    public void DropLocked(
        PlayerState killer, int killerStage, PartyShare share, ulong monsterNetworkId, in NpcActorProfile meta, Vector2 position)
    {
        wornPiece.TryDropLocked(killer, killerStage, share, monsterNetworkId, in meta, position);
        maps.TryDropKillMapLocked(killer, killerStage, in meta, monsterNetworkId, position);
        tokens.TryDropLocked(killer, killerStage, in meta, monsterNetworkId, position);
    }
}
