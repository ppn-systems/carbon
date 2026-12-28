// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.WorldBoss;

/// <summary>
/// Where the horn that calls a world boss works (ADR-201): in a singleplayer world, in the open overworld, away from
/// villages. A world that is not the overworld has no <paramref name="call"/>. Call under the world lock.
/// </summary>
internal sealed class BossHorn(
    WorldSimulation simulation,
    ChunkWorld2D chunkWorld,
    int villageSafeMarginTiles,
    float tileSize,
    WorldBossCall? call,
    WorldBossAnnouncements lines,
    bool isSingleplayer)
{
    /// <summary>Blows the horn where the player stands. It stays in the bag; on a public server nothing happens.</summary>
    public void BlowLocked(PlayerState state)
    {
        if (!isSingleplayer || state.IsDead || !simulation.Entities.IsAlive(state.Entity) || !simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
        int tileX = (int)MathF.Floor(position.X / tileSize);
        int tileY = (int)MathF.Floor(position.Y / tileSize);
        if (call is null || chunkWorld.Generator.Landmarks?.IsNearAny(tileX, tileY, villageSafeMarginTiles) == true)
        {
            lines.Tell(state.Session.ConnectionId, SystemNoticeKind.WorldBossHornNotHere);
            return;
        }

        call.TryBeginLocked(state);
    }
}
