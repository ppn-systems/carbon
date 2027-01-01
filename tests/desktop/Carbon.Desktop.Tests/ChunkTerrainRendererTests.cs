// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.Rendering.World.Terrain.Baking;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Biomes;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The terrain renderer over a real world and a graphics device with no driver behind it.</summary>
public sealed class ChunkTerrainRendererTests : IDisposable
{
    private readonly GL _gl = HeadlessGl.Create();
    private readonly GraphicsDevice _device;
    private readonly ManualClock _clock = new();
    private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(1337UL));
    private readonly ChunkTerrainRenderer _renderer;
    private readonly float _span;

    public ChunkTerrainRendererTests()
    {
        _device = new GraphicsDevice(_gl);
        _renderer = new ChunkTerrainRenderer(_device, VectorArtLibrary.LoadOrDefault(TestMachine.Resources), _clock);
        _span = Chunk2D.Size * _world.TileSize;
        _world.UpdateAroundPosition(new Vector2(0.5f * _span, 0.5f * _span), 4, 7);
    }

    public void Dispose()
    {
        _renderer.Dispose();
        _device.Dispose();
        _gl.Dispose();
    }

    [Fact]
    public void Prepare_TheViewWalksOntoItsRing_NoChunkIsBakedInViewAfterTheFirstFrame()
    {
        for (int frame = 0; frame < 40; frame++)
        {
            this.Frame(this.View(0f));
        }

        int inView = _renderer.Statistics.Unplanned;

        for (float x = 0f; x <= 1f; x += 0.05f)
        {
            this.Frame(this.View(x));
        }

        _renderer.Statistics.Unplanned.Should().Be(inView);
    }

    [Fact]
    public void Prepare_ABake_ItsVerticesAreCounted()
    {
        this.Frame(this.View(0f));

        _renderer.Statistics.Vertices.Should().BePositive();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Invalidate_TheOldMeshStaysUntilTheNewOneIsBaked(bool wholeChunk)
    {
        this.Frame(this.View(0f));
        ChunkMesh2D old = this.MeshOf(0, 0);

        if (wholeChunk)
        {
            _renderer.InvalidateChunk(0, 0);
        }
        else
        {
            _renderer.InvalidateMesh(0, 0);
        }

        this.MeshOf(0, 0).Should().BeSameAs(old);
        for (int frame = 0; frame < 40; frame++)
        {
            this.Frame(this.View(0f));
        }

        this.MeshOf(0, 0).Should().NotBeSameAs(old);
    }

    [Fact]
    public void Bake_InTheBuffersOfAReplacedMesh_UploadsWhatAFreshBakeDoes()
    {
        VectorArtLibrary? art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources);
        _world.Chunks.TryGet(0, 0, out Chunk2D? chunk).Should().BeTrue();
        for (int x = 4; x < 12; x++)
        {
            _world.Buildings.ForcePlaceStructure(x, 6, StructureKind.WoodWall);
        }

        ChunkMeshBaker baker = new(_device, art);
        BakedChunk old = baker.Bake(chunk!, _world);
        for (int x = 6; x < 12; x++)
        {
            _world.Buildings.TryDemolishStructure(x, 6).Should().BeTrue();
        }

        BakedChunk reused = default;
        IReadOnlyList<object> inPlace = HeadlessGl.CaptureDraws(() => reused = baker.Bake(chunk!, _world, old.Mesh));
        BakedChunk fresh = default;
        IReadOnlyList<object> anew = HeadlessGl.CaptureDraws(() => fresh = new ChunkMeshBaker(_device, art).Bake(chunk!, _world));

        reused.Mesh.VertexCapacity.Should().Be(old.Mesh.VertexCapacity, "the buffers were taken over");
        fresh.Mesh.VertexCapacity.Should().BeLessThan(reused.Mesh.VertexCapacity);
        inPlace.Cast<HeadlessGl.BufferUpload>().Should().HaveCount(2)
            .And.BeEquivalentTo(anew.Cast<HeadlessGl.BufferUpload>(), o => o.WithStrictOrdering());
        reused.Mesh.RaisedStart.Should().Be(fresh.Mesh.RaisedStart);
        reused.Mesh.IndexCount.Should().Be(fresh.Mesh.IndexCount);
        reused.Waterfalls.Should().Equal(fresh.Waterfalls);
        reused.ShoreSpots.Should().Equal(fresh.ShoreSpots);
        reused.Mesh.Dispose();
        fresh.Mesh.Dispose();
    }

    // The wall stands beside the east edge of chunk (1, 1), which the walk reaches last, and every bake outlasts the budget.
    [Fact]
    public void InvalidateMesh_AWallMarksSeveralChunks_ItsOwnIsBakedInTheNextFrame()
    {
        IVectorArtLibrary slow = Substitute.For<IVectorArtLibrary>();
        slow.TryGetBiome(Arg.Any<byte>(), out Arg.Any<CompiledBiomeArt?>()).Returns(_ =>
        {
            _clock.Advance(ChunkBakeQueue.Budget);
            return false;
        });
        using ChunkTerrainRenderer renderer = new(_device, slow, _clock);
        RectangleF view = this.View(0f);
        renderer.Prepare(_world, in view);
        renderer.Meshes.TryGet(Chunk2D.PackKey(1, 1), out BakedChunk own).Should().BeTrue();

        (int X, int Y)[] reached = [(0, 0), (1, 0), (0, 1), (1, 1)];
        foreach ((int x, int y) in reached)
        {
            renderer.InvalidateMesh(x, y);
        }

        renderer.InvalidateMesh(1, 1, ownTile: true);
        renderer.Prepare(_world, in view);

        renderer.Meshes.TryGet(Chunk2D.PackKey(1, 1), out BakedChunk rebaked).Should().BeTrue();
        rebaked.Mesh.Should().NotBeSameAs(own.Mesh);
    }

    [Fact]
    public void InvalidateAll_TheNextFrameBakesEveryChunkInView()
    {
        this.Frame(this.View(0f));

        _renderer.InvalidateAll();
        _renderer.Meshes.Contains(Chunk2D.PackKey(0, 0)).Should().BeFalse();
        this.Frame(this.View(0f));

        _renderer.Meshes.Contains(Chunk2D.PackKey(0, 0)).Should().BeTrue();
    }

    [Fact]
    public void Frame_Steady_AllocatesNothing()
    {
        for (int frame = 0; frame < 40; frame++)
        {
            this.Frame(this.View(0f));
        }

        RectangleF view = this.View(0f);

        AllocationResult result = AllocationProbe.Measure(100, 50, _ => this.Frame(view));

        result.Bytes.Should().Be(0, result.ToString());
    }

    // A view the size of a screen on the corner of the four chunks around tile (32, 32), moved east by chunks.
    private RectangleF View(float east) => new(((1f + east) * _span) - 600f, _span - 350f, 1200f, 700f);

    private ChunkMesh2D MeshOf(int chunkX, int chunkY)
    {
        _renderer.Meshes.TryGet(Chunk2D.PackKey(chunkX, chunkY), out BakedChunk chunk).Should().BeTrue();
        return chunk.Mesh;
    }

    private void Frame(in RectangleF view)
    {
        _renderer.Prepare(_world, in view);
        Matrix4x4 projection = Matrix4x4.Identity;
        _renderer.Begin(in projection);
        _renderer.Render(_world.Chunks.Active);
        _renderer.End();
        _clock.Advance(TimeSpan.FromMilliseconds(16));
    }
}
