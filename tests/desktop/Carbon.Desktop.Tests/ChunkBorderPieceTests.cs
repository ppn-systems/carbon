// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A piece that reaches over the edge of its chunk is drawn over the ground of the neighbour.</summary>
public sealed class ChunkBorderPieceTests
{
    private const int Last = Chunk2D.Size - 1;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadOrDefault()!;

    // The mine mouth on each edge, pieces of two tiles across an upright and a level edge, and one of four across a corner.
    public static TheoryData<StructureKind, int, int, int, int> Pieces => new()
    {
        { StructureKind.CaveEntrance, Last, 10, 1, 0 },
        { StructureKind.CaveEntrance, 0, 10, -1, 0 },
        { StructureKind.CaveEntrance, 10, Last, 0, 1 },
        { StructureKind.CaveEntrance, 10, 0, 0, -1 },
        { StructureKind.RugLarge, Last, Last, 1, 1 },
        { StructureKind.Workbench, Last, 10, 1, 0 },
        { StructureKind.WoodBed, 10, Last, 0, 1 },
    };

    [Theory]
    [MemberData(nameof(Pieces))]
    public void Bake_PieceOverTheEdge_ReachesPastItInTheRaisedLayer(StructureKind piece, int tileX, int tileY, int dx, int dy)
    {
        ChunkWorld2D world = CreateWorld();
        world.Buildings.ForcePlaceStructure(tileX, tileY, piece);
        ChunkMeshBuilder builder = new();

        new ChunkGeometryBaker().Bake(builder, world.Chunks.GetOrCreate(0, 0), world, s_art);

        float span = Chunk2D.Size * world.TileSize;
        bool past = false;
        foreach (uint index in builder.Indices[builder.RaisedStart..])
        {
            Vector2 at = builder.Vertices[(int)index].Position;
            past |= (dx == 0 || (dx > 0 ? at.X > span : at.X < 0f)) && (dy == 0 || (dy > 0 ? at.Y > span : at.Y < 0f));
        }

        past.Should().BeTrue("what stands past the edge must not be drawn with the ground");
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void Render_PieceOverTheEdge_IsDrawnAfterTheGroundOfTheNeighbour(StructureKind piece, int tileX, int tileY, int dx, int dy)
    {
        ChunkWorld2D world = CreateWorld();
        world.Buildings.ForcePlaceStructure(tileX, tileY, piece);
        float span = Chunk2D.Size * world.TileSize;
        using Stage stage = new(world);

        List<HeadlessGl.Draw> draws = stage.Frame(new RectangleF(-0.5f * span, -0.5f * span, 2f * span, 2f * span));

        int standing = draws.IndexOf(stage.StandingOf(0, 0));
        int ground = draws.IndexOf(stage.GroundOf(dx, dy));
        ground.Should().BeGreaterThanOrEqualTo(0);
        standing.Should().BeGreaterThan(ground);
    }

    [Fact]
    public void Render_EveryGroundIsDrawnBeforeAnythingThatStands_InOneOrderWhereverTheViewStands()
    {
        ChunkWorld2D world = CreateWorld();
        world.Buildings.ForcePlaceStructure(Last, Last, StructureKind.CaveEntrance);
        world.Buildings.ForcePlaceStructure(Chunk2D.Size, Last, StructureKind.CaveEntrance);
        float span = Chunk2D.Size * world.TileSize;
        using Stage stage = new(world);

        List<HeadlessGl.Draw> fromWest = stage.Frame(new RectangleF(0.25f * span, 0.25f * span, span, span));
        List<HeadlessGl.Draw> fromEast = stage.Frame(new RectangleF(0.75f * span, 0.25f * span, span, span));

        foreach (List<HeadlessGl.Draw> draws in new[] { fromWest, fromEast })
        {
            draws.FindLastIndex(static draw => draw.Start == 0).Should().BeLessThan(draws.FindIndex(static draw => draw.Start > 0));
            draws.IndexOf(stage.StandingOf(0, 0)).Should().BeLessThan(draws.IndexOf(stage.StandingOf(1, 0)));
        }
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void Render_PieceOfAChunkJustOutsideTheView_IsDrawnWithoutItsGround(int dx, int dy)
    {
        ChunkWorld2D world = CreateWorld();
        int tileX = dx > 0 ? Last : 10;
        int tileY = dy > 0 ? Last : 10;
        world.Buildings.ForcePlaceStructure(tileX, tileY, StructureKind.CaveEntrance);
        float span = Chunk2D.Size * world.TileSize;
        using Stage stage = new(world);

        // The view starts a few pixels past the edge, in the first frame: chunk (0, 0) is not in it, its mine mouth is.
        List<HeadlessGl.Draw> draws = stage.Frame(new RectangleF(
            dx > 0 ? span + 4f : 0.25f * span, dy > 0 ? span + 4f : 0.25f * span, 0.5f * span, 0.5f * span));

        draws.Should().Contain(stage.StandingOf(0, 0));
        draws.Should().NotContain(stage.GroundOf(0, 0));
    }

    // Four tiles past the edge only a wide piece can still show, so only its chunk costs a draw call.
    [Theory]
    [InlineData(StructureKind.HotSpring, true)]
    [InlineData(StructureKind.CaveEntrance, false)]
    public void Render_ViewFartherOffThanMostPiecesReach_DrawsOnlyAChunkWithAWideOne(StructureKind piece, bool drawn)
    {
        ChunkWorld2D world = CreateWorld();
        world.Buildings.ForcePlaceStructure(Last, 10, piece);
        float span = Chunk2D.Size * world.TileSize;
        using Stage stage = new(world);

        List<HeadlessGl.Draw> draws = stage.Frame(new RectangleF(span + (4f * world.TileSize), 0.25f * span, 0.5f * span, 0.5f * span));

        draws.Contains(stage.StandingOf(0, 0)).Should().Be(drawn);
    }

    [Fact]
    public void OverhangTiles_HoldsEveryShippedDrawingOfAPiece()
    {
        const float Tile = 32f;
        ChunkMeshBuilder builder = new();
        List<string> beyond = [];
        foreach (StructureKind kind in Enum.GetValues<StructureKind>())
        {
            if (!s_art.TryGetStructure((byte)kind, out CompiledStructureArt? art))
            {
                continue;
            }

            foreach (StructureRotation rotation in Enum.GetValues<StructureRotation>())
            {
                foreach (bool open in new[] { false, true })
                {
                    StructureDrawing drawing = StructureDrawing.Of(art, rotation, StructureCategory.Furniture, open);
                    builder.Clear();
                    VectorMeshBaker.StampFootprintShapes(
                        builder, drawing.Shapes, 0f, 0f, Tile, drawing.TilesWide, drawing.TilesHigh, drawing.Turns);
                    float low = -ChunkRange.OverhangTiles * Tile;
                    float high = (1 + ChunkRange.OverhangTiles) * Tile;
                    foreach (GroundVertex vertex in builder.Vertices)
                    {
                        if (vertex.Position.X < low || vertex.Position.X > high || vertex.Position.Y < low || vertex.Position.Y > high)
                        {
                            beyond.Add($"{art.Id} {rotation}: {vertex.Position}");
                            break;
                        }
                    }
                }
            }
        }

        beyond.Should().BeEmpty("a chunk farther off than the reach is not asked for its pieces");
    }

    // The nine chunks around the origin.
    private static ChunkWorld2D CreateWorld()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
            {
                _ = world.Chunks.GetOrCreate(x, y);
            }
        }

        return world;
    }

    // The terrain renderer on a graphics device with no driver, and what it draws.
    private sealed class Stage : IDisposable
    {
        private readonly GL _gl = HeadlessGl.Create();
        private readonly GraphicsDevice _device;
        private readonly ChunkTerrainRenderer _renderer;
        private readonly ChunkWorld2D _world;

        public Stage(ChunkWorld2D world)
        {
            _world = world;
            _device = new GraphicsDevice(_gl);
            _renderer = new ChunkTerrainRenderer(_device, s_art, new ManualClock());
        }

        public List<HeadlessGl.Draw> Frame(RectangleF view)
        {
            _renderer.Prepare(_world, in view);
            return
            [
                .. HeadlessGl.CaptureDraws(() =>
                {
                    Matrix4x4 projection = Matrix4x4.Identity;
                    _renderer.Begin(in projection);
                    _renderer.Render(_world.Chunks.Active);
                    _renderer.End();
                }).OfType<HeadlessGl.Draw>(),
            ];
        }

        public HeadlessGl.Draw GroundOf(int chunkX, int chunkY)
        {
            ChunkMesh2D mesh = this.MeshOf(chunkX, chunkY);
            return new HeadlessGl.Draw((uint)GLEnum.Triangles, mesh.RaisedStart, 0);
        }

        public HeadlessGl.Draw StandingOf(int chunkX, int chunkY)
        {
            ChunkMesh2D mesh = this.MeshOf(chunkX, chunkY);
            return new HeadlessGl.Draw((uint)GLEnum.Triangles, mesh.IndexCount - mesh.RaisedStart, mesh.RaisedStart * sizeof(uint));
        }

        public void Dispose()
        {
            _renderer.Dispose();
            _device.Dispose();
            _gl.Dispose();
        }

        private ChunkMesh2D MeshOf(int chunkX, int chunkY)
        {
            _renderer.Meshes.TryGet(Chunk2D.PackKey(chunkX, chunkY), out BakedChunk chunk).Should().BeTrue();
            return chunk.Mesh;
        }
    }
}
