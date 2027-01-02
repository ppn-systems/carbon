// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.World.Terrain.Baking;
using Carbon.App.Rendering.World.Underground;
using Carbon.Maps.Biomes;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>
/// The ground of the places under the ground, one tile at a time: rock and its walls, the floor of the place, the shade on
/// it and what is cut into either. Each tile draws its own square only. Owned by one baker; not thread-safe.
/// </summary>
internal sealed class UndergroundBaker(ChunkGroundSampler tiles)
{
    private const int WardenSpan = 4;
    // The hall's back wall is often farther from the chest than the crypt's floor reaches.
    private const int WardenDepth = 16;

    // The landmarks of the squares the chunk being baked reaches into: at most three each way.
    private readonly CaveLandmark[] _landmarks = new CaveLandmark[9];
    private readonly LavaTiles _lava = new();
    private ChunkWorld2D? _world;
    private ChunkWorld2D? _lavaWorld;
    private int _landmarkCount;

    /// <summary>Finds the landmarks of a chunk before its tiles are baked.</summary>
    public void Begin(Chunk2D chunk, ChunkWorld2D world)
    {
        this.Keep(world);
        _world = world;
        _landmarkCount = 0;
        if (world.Generator is not ICavernPocketSites)
        {
            return;
        }

        WorldRock rock = new(world);
        int x0 = chunk.ChunkX * Chunk2D.Size;
        int y0 = chunk.ChunkY * Chunk2D.Size;
        for (int sy = FloorDiv(y0 - 1, CaveLandmarks.Square); sy <= FloorDiv(y0 + Chunk2D.Size, CaveLandmarks.Square); sy++)
        {
            for (int sx = FloorDiv(x0, CaveLandmarks.Square); sx <= FloorDiv(x0 + Chunk2D.Size - 1, CaveLandmarks.Square); sx++)
            {
                if (CaveLandmarks.TryFind(sx, sy, in rock, out CaveLandmark landmark) &&
                    UndergroundPlaces.At(world.Generator, landmark.TileX, landmark.TileY).Place == UndergroundPlace.Cave)
                {
                    _landmarks[_landmarkCount++] = landmark;
                }
            }
        }
    }

    /// <summary>Bakes one tile of the underground.</summary>
    /// <param name="builder">Destination builder.</param>
    /// <param name="lx">Column in the chunk.</param>
    /// <param name="ly">Row in the chunk.</param>
    /// <param name="tileX">World column.</param>
    /// <param name="tileY">World row.</param>
    public void Bake(ChunkMeshBuilder builder, int lx, int ly, int tileX, int tileY)
    {
        ChunkWorld2D world = _world ?? throw new InvalidOperationException("Begin names the world first.");
        UndergroundSpot spot = UndergroundPlaces.At(world.Generator, tileX, tileY);
        TileCanvas canvas = new(builder, tileX, tileY, world.TileSize);
        RockNeighbourhood around = new(tiles, lx, ly);
        if (spot.Place == UndergroundPlace.Deep)
        {
            if (around.Rock(0, 0))
            {
                BiomeKind land = tiles.Deep?.Mixed(tileX, tileY) ?? spot.Region;
                WallStyle rock = DeepLooks.Of(land).Wall;
                RockPainter.Paint(in canvas, in around, in rock);
                FarRockPainter.Paint(in canvas, in around, land);
                DeepRimPainter.Paint(in canvas, in around, DeepLooks.Of(land).Rim);
            }
            else
            {
                LavaPainter.Paint(_lava, in canvas, in around, spot.Region);
            }

            return;
        }

        if (around.Rock(0, 0))
        {
            bool masonry = spot.Place != UndergroundPlace.Cave ||
                this.IsHallWall(tileX, tileY) || (around.Rock(0, 1) && this.IsHallWall(tileX, tileY + 1));
            WallStyle wall = masonry ? WallStyle.Ashlar(spot.Mine) : WallStyle.Rough(spot.Mine);
            RockPainter.Paint(in canvas, in around, in wall);
            this.PaintInWall(in canvas, in around);
            return;
        }

        FloorStyle floor = FloorStyle.Of(spot.Place, spot.Mine);
        if (spot.Place == UndergroundPlace.Cave)
        {
            CaveFloorPainter.Paint(in canvas, in around, in floor);
        }
        else
        {
            SlabFloorPainter.Paint(in canvas, in around, spot.Place, in floor);
        }

        if (spot.Place is UndergroundPlace.RiftRoom or UndergroundPlace.TowerArena)
        {
            SealPainter.Paint(in canvas, in spot);
        }

        FloorShadePainter.Paint(in canvas, in around);
        this.PaintOnFloor(in canvas);
    }

    /// <summary>Lays on a tile of the underworld's floor what reaches onto it from a lake of lava beside it.</summary>
    /// <param name="builder">Destination builder.</param>
    /// <param name="lx">Column in the chunk.</param>
    /// <param name="ly">Row in the chunk.</param>
    /// <param name="tileX">World column.</param>
    /// <param name="tileY">World row.</param>
    public void BakeLavaShore(ChunkMeshBuilder builder, int lx, int ly, int tileX, int tileY)
    {
        ChunkWorld2D world = _world ?? throw new InvalidOperationException("Begin names the world first.");
        TileCanvas canvas = new(builder, tileX, tileY, world.TileSize);
        RockNeighbourhood around = new(tiles, lx, ly);
        LavaPainter.PaintShore(_lava, in canvas, in around, UndergroundPlaces.At(world.Generator, tileX, tileY).Region);
    }

    /// <summary>
    /// Paints ahead what a tile of the underworld will show of a lake of lava; gives whether there was anything to paint.
    /// </summary>
    /// <param name="world">The streaming world.</param>
    /// <param name="lx">Column in the chunk.</param>
    /// <param name="ly">Row in the chunk.</param>
    /// <param name="tileX">World column.</param>
    /// <param name="tileY">World row.</param>
    public bool PrepareLava(ChunkWorld2D world, int lx, int ly, int tileX, int tileY)
    {
        this.Keep(world);
        RockNeighbourhood around = new(tiles, lx, ly);
        bool molten = around.Lava(0, 0);
        if ((!molten && tiles.Tile(lx, ly).IsSolid) || !LavaPainter.Reaches(in around))
        {
            return false;
        }

        BiomeKind land = UndergroundPlaces.At(world.Generator, tileX, tileY).Region;
        return LavaPainter.Prepare(_lava, tileX, tileY, in around, land, molten);
    }

    // The painted lava is dropped with its world, as the glows of the deep are.
    private void Keep(ChunkWorld2D world)
    {
        if (!ReferenceEquals(world, _lavaWorld))
        {
            _lavaWorld = world;
            _lava.Clear();
        }
    }

    // The pool of a thin fall lies on the floor below its wall.
    private void PaintOnFloor(in TileCanvas canvas)
    {
        for (int i = 0; i < _landmarkCount; i++)
        {
            CaveLandmark landmark = _landmarks[i];
            if (landmark.Kind == CaveLandmarkKind.ThinFall && canvas.TileY == landmark.TileY + 1 &&
                canvas.TileX >= landmark.TileX && canvas.TileX < landmark.TileX + landmark.Width)
            {
                CaveLandmarkPainter.Paint(in canvas, in landmark);
            }
        }
    }

    private void PaintInWall(in TileCanvas canvas, in RockNeighbourhood around)
    {
        for (int i = 0; i < _landmarkCount; i++)
        {
            CaveLandmark landmark = _landmarks[i];
            if (canvas.TileX >= landmark.TileX && canvas.TileX < landmark.TileX + landmark.Width &&
                (canvas.TileY == landmark.TileY || canvas.TileY == landmark.TileY - 1))
            {
                CaveLandmarkPainter.Paint(in canvas, in landmark);
            }
        }

        // A tall wall's face lies in this tile and in the one above it.
        for (int row = 0; row <= 1; row++)
        {
            if (around.Rock(0, row) && !around.Rock(0, row + 1) && this.HoldsWarden(canvas.TileX, canvas.TileY + row))
            {
                WardenPainter.Paint(in canvas, canvas.TileY + row);
            }
        }
    }

    // A warden stands in every second column of the crypt's wall behind the chest.
    private bool HoldsWarden(int tileX, int tileY) =>
        this.IsHallWall(tileX, tileY) && this.TryGetChestBelow(tileX, tileY, out int aside) && aside <= WardenSpan && (aside & 1) == 0;

    // The first wall north of the chest is the crypt's own, cut stone like its floor: nothing but floor lies between.
    private bool IsHallWall(int tileX, int tileY)
    {
        if (!this.TryGetChestBelow(tileX, tileY, out int aside) || aside > WardenSpan + 1)
        {
            return false;
        }

        ChunkWorld2D world = _world!;
        MapTile here = world.Ground.PeekTile(tileX, tileY);
        if (!CavernRock.IsRock(in here))
        {
            return false;
        }

        ICavernPocketSites caves = (ICavernPocketSites)world.Generator;
        _ = caves.TryGetPocketGrandHall(
            FloorDiv(tileX, caves.PocketStride), FloorDiv(tileY, caves.PocketStride), out _, out (int TileX, int TileY) chest);
        for (int y = tileY + 1; y < chest.TileY; y++)
        {
            MapTile between = world.Ground.PeekTile(tileX, y);
            if (CavernRock.IsRock(in between))
            {
                return false;
            }
        }

        return true;
    }

    // How far to the side of the chest a tile of the north of a hall lies; false where no chest is near below it.
    private bool TryGetChestBelow(int tileX, int tileY, out int aside)
    {
        aside = 0;
        if (_world!.Generator is not ICavernPocketSites caves ||
            !caves.TryGetPocketGrandHall(
                FloorDiv(tileX, caves.PocketStride), FloorDiv(tileY, caves.PocketStride), out _, out (int TileX, int TileY) chest))
        {
            return false;
        }

        aside = Math.Abs(tileX - chest.TileX);
        return tileY < chest.TileY && chest.TileY - tileY <= WardenDepth;
    }

    private static int FloorDiv(int value, int divisor) => (int)Math.Floor(value / (double)divisor);
}
