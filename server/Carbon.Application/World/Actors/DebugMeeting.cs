// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Actors;
using Carbon.Economy.Settlements;

namespace Carbon.Application.World.Actors;

/// <summary>
/// The two of <c>CARBON_DEBUG_MEETING</c>: the elder and the fortune teller stand two tiles apart, west of the spawn and
/// beyond talking reach, so that a capture sees two villagers look at each other. Call under the world lock.
/// </summary>
internal static class DebugMeeting
{
    private const ushort Elder = 215;
    private const int TilesWest = 6;

    public static void Stage(VillagerSpawner spawner, int spawnX, int spawnY)
    {
        SettlementOrigin origin = default;
        Stand(spawner, Elder, in origin, spawnX - TilesWest - 2, spawnY);
        Stand(spawner, WorldActorCatalog.FortuneTeller, in origin, spawnX - TilesWest, spawnY);
    }

    private static void Stand(VillagerSpawner spawner, ushort archetype, in SettlementOrigin origin, int tileX, int tileY)
    {
        SettlementPost post = new() { ArchetypeId = archetype, Place = default, Health = 100f, Speed = 24f, Patrol = 0f };
        _ = spawner.Spawn(in post, in origin, tileX, tileY, patrol: 0f);
    }
}
