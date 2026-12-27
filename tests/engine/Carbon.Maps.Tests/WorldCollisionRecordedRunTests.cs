// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Walks, pushes and rays from fixed seeds over real worlds: the open world of two seeds, a cavern pocket, Skyhaven and a
/// village with walls, doors and bridges. Every position, normal and distance is recorded bit by bit, so a change of how
/// the world stops a body leaves the digests as they are. The client predicts with this code.
/// </summary>
public sealed class WorldCollisionRecordedRunTests
{
    private const float TileSize = 32f;
    private const float Dt = 1f / 30f;

    private static readonly uint[] s_masks =
    [
        uint.MaxValue,
        uint.MaxValue & ~TerrainMask.DeepWater,
        uint.MaxValue & ~TerrainMask.Grounded,
        TerrainMask.WaterBound(uint.MaxValue, 2, 5),
    ];

    private static readonly float[] s_radii = [4f, 7f, 20f];

    [Theory]
    [InlineData("open-12345", "walks=1b36379f00b80dc4", "pushes=501c18bfce940b30", "rays=42f795fd20fc5387", "surface=e45a7d48c78c1a85")]
    [InlineData("open-777", "walks=00e757f46028c45c", "pushes=27e119d5b9610f03", "rays=f621a170c6e29606", "surface=87c4edf1f59ac135")]
    [InlineData("cavern", "walks=18a4330c4f21e02c", "pushes=cf3acef000c21aeb", "rays=bf62ffbc58aa633c", "surface=0467d5ceaaf15b05")]
    [InlineData("skyhaven", "walks=f0607e794954eb8e", "pushes=59b161feeb1bdbbd", "rays=0a31f8db7e6864f7", "surface=a0f2815562286ff6")]
    [InlineData("village", "walks=7b9c7e9ddd47909d", "pushes=3ca216f6a1110a56", "rays=5311c158bf87b673", "surface=bd23921f44adad25")]
    public void Collision_OverARecordedRun_KeepsEveryBit(string name, string walks, string pushes, string rays, string surface)
    {
        (ChunkWorld2D world, List<Vector2> sites) = Build(name);
        Recorder recorder = new(world, sites, seed: 303);

        recorder.Walk();
        recorder.Push();
        recorder.Cast();

        recorder.Pushed.Should().BeGreaterThan(500, "the pushes are made where something stands");
        recorder.Hits.Should().BeGreaterThan(200, "the rays are cast where something stands");
        recorder.Digests().Should().Equal(walks, pushes, rays, surface);
    }

    [Fact]
    public void PushAndRay_ThroughAVillage_AllocateNothing()
    {
        (ChunkWorld2D world, List<Vector2> sites) = Build("village");
        Vector2 direction = Vector2.Normalize(new Vector2(0.8f, 0.6f));

        AllocationResult result = AllocationProbe.Measure(iterations: 4000, warmupIterations: 4000, i =>
        {
            Vector2 position = sites[i % sites.Count];
            _ = world.Physics.ResolveCircleCollision(ref position, s_radii[i % s_radii.Length], s_masks[i % s_masks.Length], out _);
            Ray2D ray = new(sites[i % sites.Count], i % 2 == 0 ? direction : -direction, 200f);
            _ = world.Physics.RaycastWay(in ray, uint.MaxValue, out _);
            _ = world.Physics.RaycastSight(in ray, out _);
        });

        result.Bytes.Should().Be(0, result.ToString());
    }

    internal static (ChunkWorld2D World, List<Vector2> Sites) Build(string name) => name switch
    {
        "open-12345" => OpenWorld(12345UL),
        "open-777" => OpenWorld(777UL),
        "cavern" => Cavern(),
        "skyhaven" => Skyhaven(),
        "village" => Village(),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    // Around the spawn, the nearest deep water and the nearest cliff.
    private static (ChunkWorld2D, List<Vector2>) OpenWorld(ulong seed)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(seed), TileSize);
        (int sx, int sy) = world.SpawnTile;
        (int wx, int wy) = Nearest(world, sx, sy, (x, y) => world.Ground.PeekTile(x, y).Biome == Biomes.BiomeKind.DeepOcean);
        (int cliffX, int cliffY) = Nearest(world, sx, sy, (x, y) => world.Ground.PeekTile(x, y).HeightLevel > world.Ground.PeekTile(x, y + 1).HeightLevel);

        List<Vector2> sites = [];
        foreach ((int cx, int cy) in new[] { (sx, sy), (wx, wy), (cliffX, cliffY) })
        {
            Load(world, cx, cy);
            Collect(world, cx, cy, 40, sites);
        }

        return (world, sites);
    }

    private static (ChunkWorld2D, List<Vector2>) Cavern()
    {
        CavernWorldGenerator cavern = new(1337UL);
        CaveEntranceSite site = FirstCave(cavern.Caves);
        ChunkWorld2D world = new(cavern, TileSize);
        Load(world, site.TileX, site.TileY);
        List<Vector2> sites = [];
        Collect(world, site.TileX, site.TileY, 48, sites);
        return (world, sites);
    }

    private static (ChunkWorld2D, List<Vector2>) Skyhaven()
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(structures: TestStructures.Shipped), TileSize);
        SkyhavenLayout.MaterializeSkyhaven(world, TestStructures.Shipped);
        (int sx, int sy) = world.SpawnTile;
        Load(world, sx, sy);
        List<Vector2> sites = [];
        Collect(world, sx, sy, 48, sites);
        return (world, sites);
    }

    // A generated village, with half its doors opened, and walls, a shut and an open door and bridges laid around a house.
    private static (ChunkWorld2D, List<Vector2>) Village()
    {
        foreach ((ProceduralWorldGenerator generator, PointOfInterest poi, LandmarkLayout _) in VillageGenerationTests.Villages(42UL))
        {
            ChunkWorld2D world = new(generator, TileSize);
            Load(world, poi.TileX, poi.TileY);
            (int sx, int sy) = VillageMaterializer.SiteOfChunk(Chunk2D.ToChunkCoord(poi.TileX), Chunk2D.ToChunkCoord(poi.TileY));
            _ = VillageGenerationTests.NewMaterializer(world).Materialize(sx, sy);

            int doors = 0;
            for (int y = poi.TileY - 32; y <= poi.TileY + 32; y++)
            {
                for (int x = poi.TileX - 32; x <= poi.TileX + 32; x++)
                {
                    if (world.Buildings.TryGetStructure(x, y, out StructureTile tile) && tile.Category == StructureCategory.Door && doors++ % 2 == 0)
                    {
                        _ = world.Buildings.SetDoorState(x, y, DoorState.Open, out _);
                    }
                }
            }

            int left = poi.TileX + 3;
            int top = poi.TileY + 3;
            for (int i = 0; i < 6; i++)
            {
                world.Buildings.ForcePlaceStructure(left + i, top, StructureKind.WoodWall);
                world.Buildings.ForcePlaceStructure(left, top + i, StructureKind.StoneWall);
                world.Buildings.ForcePlaceStructure(left + i, top + 6, StructureKind.WoodBridge);
            }

            world.Buildings.ForcePlaceStructure(left + 6, top, StructureKind.WoodDoor);
            world.Buildings.ForcePlaceStructure(left, top + 7, StructureKind.WoodDoor);
            _ = world.Buildings.SetDoorState(left, top + 7, DoorState.Open, out _);
            world.Buildings.ForcePlaceStructure(left + 8, top + 2, StructureKind.RoofPillar);

            (int waterX, int waterY) = Nearest(world, poi.TileX, poi.TileY, (x, y) => WaterWading.IsWater(world.Ground.PeekTile(x, y).Biome));
            Load(world, waterX, waterY);
            for (int i = 0; i < 8; i++)
            {
                world.Buildings.ForcePlaceStructure(waterX + i, waterY, StructureKind.WoodBridge);
            }

            List<Vector2> sites = [];
            Collect(world, poi.TileX, poi.TileY, 24, sites);
            Collect(world, waterX, waterY, 12, sites);
            return (world, sites);
        }

        throw new InvalidOperationException("No village found near origin.");
    }

    private static void Load(ChunkWorld2D world, int tileX, int tileY) =>
        world.UpdateAroundPosition(new Vector2(tileX * TileSize, tileY * TileSize), chunkRadius: 2, evictionRadius: 4096);

    private static CaveEntranceSite FirstCave(CaveEntranceResolver resolver)
    {
        for (int cy = -5; cy <= 5; cy++)
        {
            for (int cx = -5; cx <= 5; cx++)
            {
                CaveEntranceSite site = resolver.GetCell(cx, cy);
                if (site.Exists)
                {
                    return site;
                }
            }
        }

        throw new InvalidOperationException("No cave found near origin.");
    }

    private static (int X, int Y) Nearest(ChunkWorld2D world, int x, int y, Func<int, int, bool> wanted)
    {
        for (int radius = 0; radius < 2000; radius += 2)
        {
            for (int i = -radius; i <= radius; i += 2)
            {
                foreach ((int tx, int ty) in new[] { (x + i, y - radius), (x + i, y + radius), (x - radius, y + i), (x + radius, y + i) })
                {
                    if (wanted(tx, ty))
                    {
                        return (tx, ty);
                    }
                }
            }
        }

        throw new InvalidOperationException($"The world of seed {world.Generator.Seed} has no such tile near ({x}, {y}).");
    }

    // The centres of the tiles that can stop somebody, at most 60 of each kind.
    private static void Collect(ChunkWorld2D world, int centreX, int centreY, int half, List<Vector2> sites)
    {
        List<Vector2>[] kinds = [[], [], [], [], []];
        for (int y = centreY - half; y <= centreY + half; y++)
        {
            for (int x = centreX - half; x <= centreX + half; x++)
            {
                MapTile tile = world.Ground.PeekTile(x, y);
                MapTile south = world.Ground.PeekTile(x, y + 1);
                MapTile east = world.Ground.PeekTile(x + 1, y);
                Vector2 at = new((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);

                if (tile.IsSolid != south.IsSolid || tile.IsSolid != east.IsSolid)
                {
                    kinds[0].Add(at);
                }

                if (tile.HeightLevel != south.HeightLevel || tile.HeightLevel != east.HeightLevel)
                {
                    kinds[1].Add(at);
                }

                if (WaterWading.IsWater(tile.Biome) != WaterWading.IsWater(south.Biome) || (tile.Biome != east.Biome && WaterWading.IsWater(tile.Biome)))
                {
                    kinds[2].Add(at);
                }

                if (world.Buildings.TryGetStructure(x, y, out _))
                {
                    kinds[3].Add(at);
                }

                if (world.Props.HasSolidPropAt(x, y))
                {
                    kinds[4].Add(at);
                }
            }
        }

        foreach (List<Vector2> kind in kinds)
        {
            int stride = Math.Max(1, kind.Count / 60);
            for (int i = 0; i < kind.Count; i += stride)
            {
                sites.Add(kind[i]);
            }
        }
    }

    private sealed class Recorder(ChunkWorld2D world, List<Vector2> sites, int seed)
    {
        private readonly Random _random = new(seed);
        private ulong _walks = Start;
        private ulong _pushes = Start;
        private ulong _rays = Start;
        private ulong _surface = Start;

        private const ulong Start = 14695981039346656037UL;

        public int Pushed { get; private set; }

        public int Hits { get; private set; }

        public string[] Digests() => [$"walks={_walks:x16}", $"pushes={_pushes:x16}", $"rays={_rays:x16}", $"surface={_surface:x16}"];

        public void Walk()
        {
            foreach (uint mask in s_masks)
            {
                foreach (float radius in s_radii)
                {
                    Collider2D collider = new(ColliderKind.Circle, radius, Mask: mask);
                    for (int walk = 0; walk < 24; walk++)
                    {
                        Vector2 position = this.Near();
                        Vector2 velocity = Vector2.Zero;
                        for (int step = 0; step < 90; step++)
                        {
                            if (step % 30 == 0)
                            {
                                velocity = this.Direction() * (60f + (_random.NextSingle() * 240f));
                            }

                            _ = MovementSystem.StepSingle(ref position, ref velocity, drag: 0f, in collider, hasCollider: true, Dt, world.Physics);
                            _walks = Add(Add(_walks, position), velocity);
                        }
                    }
                }
            }
        }

        public void Push()
        {
            foreach (uint mask in s_masks)
            {
                foreach (float radius in s_radii)
                {
                    for (int i = 0; i < 600; i++)
                    {
                        Vector2 position = this.Near();

                        // Now and then the centre lies on a tile's edge or middle, where a push has no direction of its own.
                        if (i % 5 == 0)
                        {
                            position = new Vector2(MathF.Round(position.X / 16f) * 16f, MathF.Round(position.Y / 16f) * 16f);
                        }

                        bool pushed = world.Physics.ResolveCircleCollision(ref position, radius, mask, out Vector2 normal);
                        this.Pushed += pushed ? 1 : 0;
                        _pushes = Add(Add(Add(_pushes, pushed ? 1 : 0), position), normal);
                        _surface = Add(_surface, world.Surface.HeightLevelAt(position));
                    }

                    this.PushOnTrunks(mask, radius);
                }
            }
        }

        public void Cast()
        {
            for (int i = 0; i < 4000; i++)
            {
                float length = i % 97 == 0 ? float.PositiveInfinity : 8f + (_random.NextSingle() * 400f);
                Vector2 direction = i % 11 == 0 ? Vector2.UnitX : (i % 13 == 0 ? -Vector2.UnitY : this.Direction());
                Ray2D ray = new(this.Near(), direction, length);
                bool hit = world.Physics.RaycastWay(in ray, uint.MaxValue, out RaycastHit2D found);
                this.Hits += hit ? 1 : 0;
                _rays = Add(_rays, hit ? 1 : 0);
                if (hit)
                {
                    _rays = Add(Add(Add(_rays, found.Point), found.Normal), found.Distance);
                }
            }
        }

        // A body centred on a trunk, and one just inside it.
        private void PushOnTrunks(uint mask, float radius)
        {
            for (int i = 0; i < sites.Count; i += 3)
            {
                Vector2 site = sites[i];
                if (!world.Chunks.TryGet(Chunk2D.ToChunkCoord((int)MathF.Floor(site.X / TileSize)), Chunk2D.ToChunkCoord((int)MathF.Floor(site.Y / TileSize)), out Chunk2D? chunk) ||
                    chunk is null || chunk.Props.SolidCircles.Length == 0)
                {
                    continue;
                }

                PropCircle trunk = chunk.Props.SolidCircles[i % chunk.Props.SolidCircles.Length];
                foreach (Vector2 start in new[] { trunk.Center, trunk.Center + (this.Direction() * trunk.Radius) })
                {
                    Vector2 position = start;
                    bool pushed = world.Physics.ResolveCircleCollision(ref position, radius, mask, out Vector2 normal);
                    _pushes = Add(Add(Add(_pushes, pushed ? 1 : 0), position), normal);
                }
            }
        }

        private Vector2 Near() =>
            sites[_random.Next(sites.Count)] + new Vector2((_random.NextSingle() - 0.5f) * 80f, (_random.NextSingle() - 0.5f) * 80f);

        private Vector2 Direction()
        {
            float angle = _random.NextSingle() * MathF.Tau;
            return new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }

        private static ulong Add(ulong hash, int value)
        {
            uint bits = unchecked((uint)value);
            for (int i = 0; i < 4; i++)
            {
                hash = unchecked((hash ^ ((bits >> (i * 8)) & 0xFFU)) * 1099511628211UL);
            }

            return hash;
        }

        private static ulong Add(ulong hash, float value) => Add(hash, BitConverter.SingleToInt32Bits(value));

        private static ulong Add(ulong hash, Vector2 value) => Add(Add(hash, value.X), value.Y);
    }
}
