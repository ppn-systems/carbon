// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction;
using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Outposts;

/// <summary>
/// Watches the outposts players are near (ADR-205): raises and withdraws their garrisons as <see cref="OutpostState"/>
/// says and counts who fell. Call under the world lock.
/// </summary>
internal sealed class OutpostGarrisons(
    WorldSimulation simulation,
    ChunkWorld2D chunkWorld,
    PlayerRegistry players,
    OutpostRaising raising,
    OutpostDocument settings,
    IWorldClock clock,
    ushort tickRate,
    float tileSize)
{
    // Tiles beyond the layout within which a player counts as having fought at a fall.
    private const int FightMarginTiles = 8;

    // How long the guards are seen running before they are gone.
    private const int FleeSeconds = 6;

    private readonly Dictionary<long, OutpostPlace> _places = [];
    private readonly List<OutpostPlace> _order = [];

    /// <summary>Gets or sets what mends a banner; the building rules are made after the outposts.</summary>
    public StructureStrikes? Strikes { get; set; }

    /// <summary>Gets the place whose banner stands on the tile.</summary>
    public bool TryGet(int tileX, int tileY, out OutpostPlace? place) => _places.TryGetValue(TileKey.Pack(tileX, tileY), out place);

    /// <summary>Counts the fallen every tick; once a second finds places and moves garrisons.</summary>
    public void StepLocked()
    {
        ulong tick = clock.CurrentTick;
        bool isNewSecond = (tick % tickRate) == 0UL;
        if (isNewSecond)
        {
            this.Discover();
        }

        for (int i = 0; i < _order.Count; i++)
        {
            OutpostPlace place = _order[i];
            if (place.State.IsOut)
            {
                this.Count(place, tick);
            }

            if (!isNewSecond)
            {
                continue;
            }

            float nearest = this.NearestTiles(place);
            if (place.State.Status == OutpostStatus.Freed)
            {
                if (place.Guards.Count > 0 && (tick >= place.GoneAtTick || nearest > settings.ViewTiles))
                {
                    raising.Withdraw(place);
                }

                continue;
            }

            OutpostMove move = place.State.Step(tick, nearest);

            // A held place has a whole banner: blows of an earlier visit go with its losses.
            if (place.State.Status == OutpostStatus.Held && nearest <= settings.RaiseTiles)
            {
                this.Strikes?.MendByWorldRule(place.Site.TileX, place.Site.TileY);
            }

            switch (move)
            {
                case OutpostMove.Raise:
                    if (place.State.GuardsLeft == place.State.Size && place.State.Status == OutpostStatus.Held)
                    {
                        place.Fighters.Clear();
                    }

                    raising.Raise(place, tick, isSeen: nearest <= settings.ViewTiles);
                    break;
                case OutpostMove.Withdraw:
                    raising.Withdraw(place);
                    break;
                case OutpostMove.None:
                default:
                    break;
            }
        }
    }

    /// <summary>Names the leaders that came out this tick.</summary>
    public void NameLocked()
    {
        for (int i = 0; i < _order.Count; i++)
        {
            raising.Name(_order[i]);
        }
    }

    /// <summary>Turns the garrison of a fallen place to run; whoever is left is taken away a little later (D6).</summary>
    public void Rout(OutpostPlace place)
    {
        raising.Scatter(place);
        place.GoneAtTick = clock.CurrentTick + SimulationTicks.CutOff(FleeSeconds, tickRate);
    }

    /// <summary>Adds every player at the place to those who fought there.</summary>
    public void NoteFighters(OutpostPlace place)
    {
        float reach = (OutpostLayouts.Reach + FightMarginTiles) * tileSize;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (!state.IsDead && simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, place.Centre) <= reach * reach)
            {
                _ = place.Fighters.Add(state.SourceCharacter.Id);
            }
        }
    }

    // A monster of the garrison that is gone or dead was killed: only Withdraw takes one away, and it forgets them.
    private void Count(OutpostPlace place, ulong tick)
    {
        for (int i = place.Guards.Count - 1; i >= 0; i--)
        {
            if (this.IsGone(place.Guards[i]))
            {
                place.Guards.RemoveAt(i);
                place.State.GuardFell(tick);
                this.NoteFighters(place);
            }
        }

        if (place.Leader != Entity.Null && this.IsGone(place.Leader))
        {
            place.Leader = Entity.Null;
            place.State.LeaderFell(tick);
            this.NoteFighters(place);
        }
    }

    private bool IsGone(Entity monster) =>
        !simulation.Entities.IsAlive(monster) ||
        (simulation.Entities.HasHealth(monster) && simulation.Entities.GetHealth(monster).IsDead);

    private float NearestTiles(OutpostPlace place)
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
    private void Discover()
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
            int x = (int)MathF.Floor(position.X / tileSize);
            int y = (int)MathF.Floor(position.Y / tileSize);
            (int firstX, int firstY) = OutpostResolver.CellOfTile(x - reach, y - reach);
            (int lastX, int lastY) = OutpostResolver.CellOfTile(x + reach, y + reach);
            for (int cellY = firstY; cellY <= lastY; cellY++)
            {
                for (int cellX = firstX; cellX <= lastX; cellX++)
                {
                    if (outposts.TryPeekCell(cellX, cellY, out OutpostSite site) &&
                        !_places.ContainsKey(TileKey.Pack(site.TileX, site.TileY)))
                    {
                        this.Add(in site);
                    }
                }
            }
        }
    }

    private void Add(in OutpostSite site)
    {
        OutpostTiming timing = new(
            settings.RaiseTiles, settings.ViewTiles, settings.LeaveTiles, SimulationTicks.CutOff(settings.RefillSeconds, tickRate));
        OutpostState state = new(timing, raising.RollSize(in site, clock.CurrentTick), chunkWorld.HasFallen(site.TileX, site.TileY));
        OutpostPlace place = new(site, new Vector2((site.TileX + 0.5f) * tileSize, (site.TileY + 0.5f) * tileSize), state);
        _places.Add(TileKey.Pack(site.TileX, site.TileY), place);
        _order.Add(place);
    }
}
