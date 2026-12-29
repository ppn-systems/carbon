// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Economy.Treasure;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>
/// Watches the wrecks and temples players are near (ADR-211 D3, D4): raises the guards while the chest is shut, takes
/// them away when all are far, counts who fell and opens the chest when none is left. Call under the world lock.
/// </summary>
internal sealed class SeaWatches(
    WorldSimulation simulation,
    ChunkWorld2D chunkWorld,
    PlayerRegistry players,
    WorldTables tables,
    SeaGuardRaising raising,
    SeaChestLock chestLock,
    SeaChestFill fill,
    IWorldClock clock,
    ushort tickRate,
    float tileSize)
{
    private readonly Dictionary<long, SeaPlace> _places = [];
    private readonly List<SeaPlace> _order = [];

    /// <summary>Gets the place anchored on the tile, once a player has been near it.</summary>
    public bool TryGet(int tileX, int tileY, out SeaPlace? place) => _places.TryGetValue(TileKey.Pack(tileX, tileY), out place);

    /// <summary>Counts the fallen every tick; once a second finds places and moves their guards.</summary>
    public void StepLocked()
    {
        if (tables.Treasure?.Settings.SeaPlaces is not { } settings)
        {
            return;
        }

        bool isNewSecond = (clock.CurrentTick % tickRate) == 0UL;
        if (isNewSecond)
        {
            this.Discover(settings);
        }

        for (int i = 0; i < _order.Count; i++)
        {
            SeaPlace place = _order[i];
            bool isOut = place.Guards.Count > 0 || place.Champion != Entity.Null;
            if (isOut)
            {
                this.Count(place);
                if (place.Left == 0)
                {
                    fill.Cleared(place);
                    continue;
                }
            }

            if (!isNewSecond)
            {
                continue;
            }

            float nearest = this.NearestTiles(place);
            if (place.Guards.Count > 0 || place.Champion != Entity.Null)
            {
                if (nearest > settings.LeaveTiles)
                {
                    raising.Withdraw(place);
                }
            }
            else if (nearest <= settings.RaiseTiles && this.IsShut(place))
            {
                raising.Raise(place, settings, nearest);
            }
        }
    }

    // The chest has to be there: a chunk not loaded says nothing.
    private bool IsShut(SeaPlace place)
    {
        (int x, int y) = place.Sites.ChestTile(place.Site);
        return chunkWorld.Buildings.TryGetStructure(x, y, out _) && chestLock.IsShut(x, y);
    }

    // A guard that is gone or dead was beaten: only Withdraw takes one away, and it forgets them.
    private void Count(SeaPlace place)
    {
        for (int i = place.Guards.Count - 1; i >= 0; i--)
        {
            if (this.IsGone(place.Guards[i]))
            {
                place.Guards.RemoveAt(i);
                place.Left--;
            }
        }

        if (place.Champion != Entity.Null && this.IsGone(place.Champion))
        {
            place.Champion = Entity.Null;
            place.ChampionLeft = false;
            place.Left--;
        }
    }

    private bool IsGone(Entity monster) =>
        !simulation.Entities.IsAlive(monster) ||
        (simulation.Entities.HasHealth(monster) && simulation.Entities.GetHealth(monster).IsDead);

    private float NearestTiles(SeaPlace place)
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
    private void Discover(SeaPlaceEntry settings)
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
