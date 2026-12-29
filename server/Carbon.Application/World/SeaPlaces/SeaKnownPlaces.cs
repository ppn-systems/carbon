// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Economy.Treasure;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>The wrecks and temples players have been near, and how near they are now. Call under the world lock.</summary>
internal sealed class SeaKnownPlaces(
    ChunkWorld2D chunkWorld,
    PlayerRegistry players,
    WorldSimulation simulation,
    SeaChestLock chestLock,
    float tileSize)
{
    private readonly Dictionary<long, SeaPlace> _places = [];
    private readonly List<SeaPlace> _order = [];

    /// <summary>Gets the places in the order they were found.</summary>
    public IReadOnlyList<SeaPlace> All => _order;

    /// <summary>Gets the place anchored on the tile, once a player has been near it.</summary>
    public bool TryGet(int tileX, int tileY, out SeaPlace? place) => _places.TryGetValue(TileKey.Pack(tileX, tileY), out place);

    /// <summary>Whether the chest of the place waits for its guards; a chunk not loaded says nothing.</summary>
    public bool IsShut(SeaPlace place)
    {
        (int x, int y) = place.Sites.ChestTile(place.Site);
        return chunkWorld.Buildings.TryGetStructure(x, y, out _) && chestLock.IsShut(x, y);
    }

    public float NearestTiles(SeaPlace place)
    {
        float nearest = float.MaxValue;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            if (simulation.Entities.HasTransform(pair.Value.Entity))
            {
                nearest = MathF.Min(
                    nearest, Vector2.DistanceSquared(simulation.Entities.GetTransform(pair.Value.Entity).Position, place.Centre));
            }
        }

        return nearest == float.MaxValue ? nearest : MathF.Sqrt(nearest) / tileSize;
    }

    // Only cells already resolved: the chunks that loaded around a player resolved theirs, so nothing is searched here.
    public void Discover(SeaPlaceEntry settings)
    {
        if (chunkWorld.Generator is not IPlaceWorld { Places: { } places })
        {
            return;
        }

        int reach = settings.RaiseTiles;
        for (int kind = 0; kind < places.Count; kind++)
        {
            if (places[kind] is not SeaSites sites)
            {
                continue;
            }

            foreach (KeyValuePair<ulong, PlayerState> pair in players)
            {
                if (!simulation.Entities.HasTransform(pair.Value.Entity))
                {
                    continue;
                }

                Vector2 position = simulation.Entities.GetTransform(pair.Value.Entity).Position;
                int x = (int)MathF.Floor(position.X / tileSize);
                int y = (int)MathF.Floor(position.Y / tileSize);
                (int firstX, int firstY) = sites.CellOfTile(x - reach, y - reach);
                (int lastX, int lastY) = sites.CellOfTile(x + reach, y + reach);
                for (int cellY = firstY; cellY <= lastY; cellY++)
                {
                    for (int cellX = firstX; cellX <= lastX; cellX++)
                    {
                        if (sites.TryPeekCell(cellX, cellY, out PlaceSite site) &&
                            !_places.ContainsKey(TileKey.Pack(site.TileX, site.TileY)))
                        {
                            SeaPlace place = new(sites, site, new Vector2((site.TileX + 0.5f) * tileSize, (site.TileY + 0.5f) * tileSize));
                            _places.Add(TileKey.Pack(site.TileX, site.TileY), place);
                            _order.Add(place);
                        }
                    }
                }
            }
        }
    }
}
