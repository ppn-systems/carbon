// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;

namespace Carbon.Application.World.Replication.Visibility;

/// <summary>
/// Whose side a shot is on for the one who is told of it (ADR-169): a monster's is against everybody, a player's against
/// the opponents of their own duel or guild war only. The owner of the shot is never sent. Called under the world lock.
/// </summary>
internal sealed class ShotSides(ProjectileService projectiles, PlayerRegistry players)
{
    public bool IsHostile(ulong observerConnectionId, ulong shotNetworkId)
    {
        if (!projectiles.TryGet(shotNetworkId, out ProjectileState shot))
        {
            return false;
        }

        if (!shot.FromPlayer)
        {
            return true;
        }

        return players.TryGetByConnection(observerConnectionId, out PlayerState? observer) && observer.Bout is { } bout &&
            players.TryGetByConnection(shot.OwnerConnectionId, out PlayerState? owner) && bout.IsOpponent(owner.Entity);
    }
}
