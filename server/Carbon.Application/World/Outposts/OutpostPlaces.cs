// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Time;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Outposts;

/// <summary>The outposts players have come near, in the order they were found. Call under the world lock.</summary>
internal sealed class OutpostPlaces(
    ChunkWorld2D chunkWorld,
    PlayerRegistry players,
    WorldSimulation simulation,
    OutpostRaising raising,
    OutpostDocument settings,
    WorldTicks ticks,
    float tileSize)
{
    private readonly Dictionary<long, OutpostPlace> _places = [];
    private readonly List<OutpostPlace> _order = [];

    public int Count => _order.Count;

    public OutpostPlace this[int index] => _order[index];

    /// <summary>Gets the place whose banner stands on the tile.</summary>
    public bool TryGet(int tileX, int tileY, out OutpostPlace? place) => _places.TryGetValue(TileKey.Pack(tileX, tileY), out place);

    // Only cells already resolved: the chunks that loaded around a player resolved theirs, so nothing is searched here.
    public void Discover()
    {
        if (chunkWorld.Generator is not IOutpostSites { Outposts: { } outposts })
        {
            return;
        }

        int reach = settings.RaiseTiles;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            if (!simulation.Entities.HasTransform(pair.Value.Entity))
            {
                continue;
            }

            Vector2 position = simulation.Entities.GetTransform(pair.Value.Entity).Position;
            (int x, int y) = TileSpace.TileOf(position, tileSize);
            foreach ((int cellX, int cellY) in OutpostResolver.Grid.CellsOver(GridRect.At(x, y).Grown(reach)))
            {
                if (outposts.TryPeekCell(cellX, cellY, out OutpostSite site) &&
                    !_places.ContainsKey(TileKey.Pack(site.TileX, site.TileY)))
                {
                    this.Add(in site);
                }
            }
        }
    }

    private void Add(in OutpostSite site)
    {
        OutpostTiming timing = new(
            settings.RaiseTiles, settings.ViewTiles, settings.LeaveTiles, SimulationTicks.CutOff(settings.RefillSeconds, ticks.Rate));
        OutpostState state = new(timing, raising.RollSize(in site, ticks.Now), chunkWorld.HasFallen(site.TileX, site.TileY));
        OutpostPlace place = new(site, TileSpace.Middle(site.TileX, site.TileY, tileSize), state);
        _places.Add(TileKey.Pack(site.TileX, site.TileY), place);
        _order.Add(place);
    }
}
