// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Economy.WorldBoss;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.WorldBoss;

/// <summary>
/// Looks for open ground for the boss of a turn, one bounded step a tick: a try samples the ground and loads chunks, and all
/// of that in one tick would stall the world. Call under the world lock.
/// </summary>
internal sealed class WorldBossSpotSearch(ChunkWorld2D chunkWorld, GameplayEntropy entropy, WorldTables tables, float tileSize)
{
    private const int Attempts = 200;

    // Open walkable ground this far around the spot.
    private const int OpenTiles = 8;

    // A try is at most 11 steps: the draw, 6 of ground and 4 chunks.
    private const int GroundRowsPerStep = 3;
    private const int GroundSteps = ((2 * OpenTiles) + GroundRowsPerStep) / GroundRowsPerStep;

    private int _attempt;
    private int _step;
    private (int X, int Y) _tile;

    /// <summary>Gets the turn searched for.</summary>
    public long Turn { get; private set; } = long.MinValue;

    /// <summary>Gets whether the search has ended.</summary>
    public bool IsDone { get; private set; }

    /// <summary>Gets whether it ended with a spot.</summary>
    public bool Found => _attempt < Attempts;

    public (int X, int Y) Tile => _tile;

    /// <summary>Gets the middle of the spot's tile.</summary>
    public Vector2 Spot => new((_tile.X + 0.5f) * tileSize, (_tile.Y + 0.5f) * tileSize);

    /// <summary>Starts the search of <paramref name="turn"/>, if it is not the one running.</summary>
    public void Start(long turn)
    {
        if (turn == this.Turn)
        {
            return;
        }

        this.Turn = turn;
        _attempt = 0;
        _step = 0;
        this.IsDone = false;
    }

    // One step: the draw of a candidate, a few rows of its ground, or the props of one chunk around it. Each try is drawn from the key, the turn
    // and its number, so the spot does not depend on when the steps ran.
    public void StepLocked(WorldBossDocument settings)
    {
        if (_attempt >= Attempts)
        {
            this.IsDone = true;
            return;
        }

        if (_step == 0)
        {
            if (this.TryDrawTileLocked(settings, out _tile))
            {
                _step++;
            }
            else
            {
                this.NextTry();
            }

            return;
        }

        (int tx, int ty) = _tile;
        if (_step <= GroundSteps)
        {
            if (this.IsOpenGroundLocked(tx, ty, -OpenTiles + ((_step - 1) * GroundRowsPerStep)))
            {
                _step++;
            }
            else
            {
                this.NextTry();
            }

            return;
        }

        int chunk = _step - GroundSteps - 1;
        int firstX = Chunk2D.ToChunkCoord(tx - OpenTiles);
        int firstY = Chunk2D.ToChunkCoord(ty - OpenTiles);
        int wide = Chunk2D.ToChunkCoord(tx + OpenTiles) - firstX + 1;
        int high = Chunk2D.ToChunkCoord(ty + OpenTiles) - firstY + 1;
        if (!this.IsFreeOfPropsLocked(tx, ty, firstX + (chunk % wide), firstY + (chunk / wide)))
        {
            this.NextTry();
        }
        else if (chunk + 1 < wide * high)
        {
            _step++;
        }
        else if (this.IsBuiltAroundLocked(settings, tx, ty))
        {
            this.NextTry();
        }
        else
        {
            this.IsDone = true;
        }
    }

    /// <summary>
    /// Nothing stops building before the announcement, so the clearance of a found spot is looked at once more. Built on, the
    /// search goes on with the next try and this says no.
    /// </summary>
    public bool IsStillClearLocked(WorldBossDocument settings)
    {
        if (!this.Found || !this.IsBuiltAroundLocked(settings, _tile.X, _tile.Y))
        {
            return true;
        }

        this.NextTry();
        this.IsDone = false;
        return false;
    }

    // The first look at a village site spaces it against its neighbours and costs tens of milliseconds, so the sites a
    // search can ask about are built with the world, before its first tick.
    public void PrepareSites()
    {
        if (tables.Economy?.WorldBoss is not { Settings: { } settings } || chunkWorld.Generator.Landmarks is not { } landmarks)
        {
            return;
        }

        Vector2 origin = chunkWorld.SpawnWorldPosition / tileSize;
        int reach = settings.MaxSpawnTiles + settings.LeashTiles + settings.VillageMarginTiles;
        for (int y = SiteOf(origin.Y - reach); y <= SiteOf(origin.Y + reach); y++)
        {
            for (int x = SiteOf(origin.X - reach); x <= SiteOf(origin.X + reach); x++)
            {
                _ = landmarks.GetSite(x, y);
            }
        }

        static int SiteOf(float tile) => (int)MathF.Floor(tile / PointOfInterestResolver.SiteSize);
    }

    private void NextTry()
    {
        _attempt++;
        _step = 0;
    }

    // Walkable ground in the ring around the spawn point, out of the leash's reach of any village (ADR-102 D2).
    private bool TryDrawTileLocked(WorldBossDocument settings, out (int X, int Y) tile)
    {
        DeterministicRandom random = entropy.WorldBossKey.CreateRandom(GameplayDomain.WorldBoss, (ulong)this.Turn, 2UL + (ulong)_attempt);
        Vector2 origin = chunkWorld.SpawnWorldPosition;
        float min = settings.MinSpawnTiles;
        float max = settings.MaxSpawnTiles;
        float angle = random.NextFloat() * MathF.Tau;
        float tiles = MathF.Sqrt((min * min) + (random.NextFloat() * ((max * max) - (min * min))));
        int tx = (int)MathF.Floor((origin.X / tileSize) + (MathF.Cos(angle) * tiles));
        int ty = (int)MathF.Floor((origin.Y / tileSize) + (MathF.Sin(angle) * tiles));
        tile = (tx, ty);
        float away = Vector2.Distance(new Vector2((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize), origin) / tileSize;

        // The leash may take the boss that far from the spot, and the safe margin of a village starts there.
        return away >= min && away <= max &&
            chunkWorld.Generator.Landmarks?.IsNearAny(tx, ty, settings.LeashTiles + settings.VillageMarginTiles) != true;
    }

    private bool IsOpenGroundLocked(int tx, int ty, int firstRow)
    {
        for (int dy = firstRow; dy < firstRow + GroundRowsPerStep && dy <= OpenTiles; dy++)
        {
            for (int dx = -OpenTiles; dx <= OpenTiles; dx++)
            {
                if ((dx * dx) + (dy * dy) > OpenTiles * OpenTiles)
                {
                    continue;
                }

                MapTile ground = chunkWorld.Ground.PeekTile(tx + dx, ty + dy);
                if (ground.IsSolid || ground.Biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater)
                {
                    return false;
                }
            }
        }

        return true;
    }

    // The props need the chunk loaded, so that the answer does not depend on who stood where.
    private bool IsFreeOfPropsLocked(int tx, int ty, int chunkX, int chunkY)
    {
        for (int dy = -OpenTiles; dy <= OpenTiles; dy++)
        {
            for (int dx = -OpenTiles; dx <= OpenTiles; dx++)
            {
                if ((dx * dx) + (dy * dy) > OpenTiles * OpenTiles ||
                    Chunk2D.ToChunkCoord(tx + dx) != chunkX || Chunk2D.ToChunkCoord(ty + dy) != chunkY)
                {
                    continue;
                }

                _ = chunkWorld.Chunks.LoadTile(tx + dx, ty + dy);
                if (chunkWorld.Props.HasSolidPropAt(tx + dx, ty + dy))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool IsBuiltAroundLocked(WorldBossDocument settings, int tx, int ty)
    {
        foreach (KeyValuePair<(int X, int Y), StructureTile> placed in chunkWorld.Buildings.PlacedStructures)
        {
            if (WorldBossRules.IsInClearance(settings, placed.Key.X - tx, placed.Key.Y - ty))
            {
                return true;
            }
        }

        return false;
    }
}
