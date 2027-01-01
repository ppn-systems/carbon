// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using BenchmarkDotNet.Attributes;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Biomes;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Testing;

namespace Carbon.Benchmarks;

/// <summary>
/// What turning shapes into triangles costs on the client: figures and trees into the batch of a frame, biome details into
/// the mesh of a chunk. The batch queues over a GL with no driver behind it, so the upload and the draw cost nothing.
/// </summary>
[MemoryDiagnoser]
public class ShapeDrawingBenchmarks : IDisposable
{
    private const float ArtPixel = 1.5f;
    private const int Monsters = 20;
    private const int Trees = 40;
    private const int Details = 160;
    private const float TileSize = 48f;

    private readonly Direction8[] _directions = [Direction8.South, Direction8.East, Direction8.North, Direction8.West];
    private readonly CompiledVectorRig[] _monsters = new CompiledVectorRig[Monsters];
    private readonly MapProp[] _trees = new MapProp[Trees];
    private readonly ChunkMeshBuilder _builder = new();
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private GeometryBatch _batch = null!;
    private VectorArtLibrary _art = null!;
    private CompiledVectorRig _hero = null!;
    private CompiledItemVectorArt _sword = null!;
    private CompiledVectorShape[][] _details = null!;
    private VisualEquipmentLoadout _loadout;

    /// <summary>Loads the shipped art and places what is drawn.</summary>
    [GlobalSetup]
    public void Setup()
    {
        string root = VectorArtValidator.TryFindArtRootDirectory(BenchmarkResources.Roots())
            ?? throw new InvalidOperationException("The art root was not found.");
        _art = VectorArtLibrary.LoadFromDirectory(root);
        _batch = new GeometryBatch(_device) { MinLineThickness = ArtPixel };

        _hero = _art.TryGetCharacterRig("characters/base_hero.cvg.json", out CompiledVectorRig? hero)
            ? hero
            : throw new InvalidOperationException("The hero rig is missing.");
        _sword = _art.TryGetItem(3, out CompiledItemVectorArt? sword) ? sword : throw new InvalidOperationException("The sword is missing.");
        _loadout = new VisualEquipmentLoadout(17, 18, 19, 20, 3);

        List<CompiledVectorRig> monsters = [];
        for (ushort id = 0; id < 1000 && monsters.Count < Monsters; id++)
        {
            if (_art.TryGetMonster(id, out CompiledVectorRig? monster))
            {
                monsters.Add(monster);
            }
        }

        for (int i = 0; i < Monsters; i++)
        {
            _monsters[i] = monsters[i % monsters.Count];
        }

        MapPropKind[] kinds = [MapPropKind.OakTree, MapPropKind.PineTree, MapPropKind.BirchTree, MapPropKind.WillowTree];
        for (int i = 0; i < Trees; i++)
        {
            MapProp tree = MapProp.Create(
                kinds[i % kinds.Length],
                new PropSite((i, 0), new Vector2(37f * (i % 8), 41f * (i / 8))),
                14f,
                isSolid: true,
                default);
            _trees[i] = tree with { GrowthStage = TreeGrowthStage.Mature };
        }

        _details = _art.TryGetBiome((byte)BiomeKind.LushPlains, out CompiledBiomeArt? biome) && biome.Details.Variants.Length > 0
            ? biome.Details.Variants
            : throw new InvalidOperationException("The plains have no details.");
    }

    /// <summary>One hero in armour with a sword in the hand.</summary>
    [Benchmark]
    public void ArmedHero()
    {
        _batch.Begin();
        VectorRigRenderer.DrawEntityRig(
            _batch, _hero, new Vector2(100f, 100f), Direction8.East, "walk", 0.37f, isNormalized: false,
            equippedItem: _sword, equipment: _loadout, art: _art, overlayTime: 0.37f);
        _batch.End();
    }

    /// <summary>Twenty monsters, seen from four sides.</summary>
    [Benchmark]
    public void TwentyMonsters()
    {
        _batch.Begin();
        for (int i = 0; i < Monsters; i++)
        {
            VectorRigRenderer.DrawEntityRig(
                _batch, _monsters[i], new Vector2(48f * (i % 5), 48f * (i / 5)), _directions[i % 4], "walk", 0.37f,
                isNormalized: false, art: _art, overlayTime: 0.37f);
        }

        _batch.End();
    }

    /// <summary>Forty trees, trunk and crown.</summary>
    [Benchmark]
    public void WoodOfFortyTrees()
    {
        _batch.Begin();
        for (int i = 0; i < Trees; i++)
        {
            VectorPropRenderer.DrawGround(_batch, in _trees[i], _art);
            VectorPropRenderer.DrawCanopy(_batch, in _trees[i], _art, 255);
        }

        _batch.End();
    }

    /// <summary>The biome details of one chunk, baked.</summary>
    [Benchmark]
    public int BakedChunkDetails()
    {
        _builder.Clear();
        for (int i = 0; i < Details; i++)
        {
            VectorMeshBaker.StampTileShapes(
                _builder, _details[i % _details.Length], TileSize * (i % 32), TileSize * (i / 32), TileSize, (i & 1) != 0);
        }

        return _builder.VertexCount;
    }

    /// <summary>Frees the batch and the device.</summary>
    [GlobalCleanup]
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Frees the batch and the device when <paramref name="disposing"/>.</summary>
    /// <param name="disposing">Whether managed objects are freed.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _batch?.Dispose();
            _device.Dispose();
        }
    }
}
