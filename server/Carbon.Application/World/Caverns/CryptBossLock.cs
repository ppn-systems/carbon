// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>A crypt chest stays shut while a boss stands near it. Call under the world lock.</summary>
internal sealed class CryptBossLock(
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    float tileSize,
    uint monsterLayer) : IChestLock
{
    /// <summary>How far from the chest, in tiles, a boss still holds it.</summary>
    public const float RadiusTiles = 22f;

    private readonly Entity[] _overlapScratch = new Entity[32];

    /// <inheritdoc />
    public StructureKind Seals => StructureKind.CryptChest;

    /// <summary>
    /// Returns <see langword="true"/> if an alive boss monster is within <c>22</c> tiles of
    /// (<paramref name="tileX"/>, <paramref name="tileY"/>), locking nearby <c>CryptChest</c>s.
    /// </summary>
    public bool IsShut(int tileX, int tileY)
    {
        Vector2 center = TileSpace.Middle(tileX, tileY, tileSize);
        float radius = RadiusTiles * tileSize;
        simulation.Overlaps.Circle(center, radius, _overlapScratch, out int count, monsterLayer);

        for (int i = 0; i < count; i++)
        {
            Entity entity = _overlapScratch[i];
            if (!simulation.Entities.IsAlive(entity) ||
                !simulation.TryGetNetworkIdentity(entity, out NetworkIdentity netId) ||
                !actorsByNetworkId.TryGetValue(netId.NetworkId, out NpcActorProfile actor))
            {
                continue;
            }

            if (actor.Rank == MonsterRank.Boss)
            {
                return true;
            }
        }

        return false;
    }
}
