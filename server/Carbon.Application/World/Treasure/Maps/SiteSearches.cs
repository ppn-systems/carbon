// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Application.World.Core;
using Carbon.Creatures;
using Carbon.Economy.Treasure;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Maps.Treasure;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Treasure.Maps;

/// <summary>
/// The search for a hiding place: run off the tick over the generator's pure samples, never under a building, and never
/// answered sooner than the study of the map takes, so that the wait tells nothing. Call under the world lock.
/// </summary>
internal sealed class SiteSearches(
    ChunkWorld2D chunkWorld, CreatureSystems creatures, TreasureRolls rolls, IWorldClock clock, float frequency, ushort tickRate)
{
    /// <summary>Seconds between using a map and the circle, long enough to hide how long the search took.</summary>
    private const float StudySeconds = 2f;

    /// <summary>No structure may stand this close to a treasure.</summary>
    private const int BuildingMarginTiles = 8;

    /// <summary>A map that was just used: its search runs from the tile the player stands on.</summary>
    public TreasureSearch Start(TreasureTable table, ulong ownerId, ulong connectionId, TreasureMap map, (int X, int Y) from) => new()
    {
        ConnectionId = connectionId,
        MapItemId = map.ItemId,
        Tier = map.Tier,
        PlayerX = from.X,
        PlayerY = from.Y,
        ReadyTick = clock.CurrentTick + SimulationTicks.CutOff(StudySeconds, tickRate),
        Site = this.SearchAsync(table, ownerId, from.X, from.Y),
    };

    public bool IsReady(TreasureSearch search) => clock.CurrentTick >= search.ReadyTick && search.Site.IsCompleted;

    /// <summary>Searches again, up to twice, when somebody built on the chosen spot.</summary>
    public bool TrySearchAgain(TreasureTable table, ulong ownerId, TreasureSearch search)
    {
        if (!search.Site.IsCompletedSuccessfully || search.Site.Result is not { } site || !this.IsBuiltOn(site) || ++search.Attempts >= 3)
        {
            return false;
        }

        search.Site = this.SearchAsync(table, ownerId, search.PlayerX, search.PlayerY);
        return true;
    }

    /// <summary>The tile a finished search found, unless it failed or was built on since.</summary>
    public (int X, int Y)? SiteOf(TreasureSearch search) =>
        search.Site.IsCompletedSuccessfully && search.Site.Result is { } site && !this.IsBuiltOn(site) ? site : null;

    private Task<(int X, int Y)?> SearchAsync(TreasureTable table, ulong ownerId, int x, int y)
    {
        ulong seed = rolls.NextLocked(rolls.Key, ownerId).NextULong();
        IWorldGenerator generator = chunkWorld.Generator;
        float scale = frequency;
        int margin = creatures.Spawner.VillageSafeMarginTiles;
        TreasureDocument settings = table.Settings;
        return Task.Run(() => TreasureSiteSearch.Find(
            (tx, ty) => generator.SampleTile(tx, ty, scale),
            (tx, ty) => generator.Landmarks is { } landmarks && landmarks.IsNearAny(tx, ty, margin),
            x,
            y,
            settings.MinDistanceTiles,
            settings.MaxDistanceTiles,
            seed));
    }

    private bool IsBuiltOn((int X, int Y) tile)
    {
        for (int y = tile.Y - BuildingMarginTiles; y <= tile.Y + BuildingMarginTiles; y++)
        {
            for (int x = tile.X - BuildingMarginTiles; x <= tile.X + BuildingMarginTiles; x++)
            {
                if (chunkWorld.Buildings.TryGetStructure(x, y, out _))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
