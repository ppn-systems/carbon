// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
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
        _renderer = new ChunkTerrainRenderer(_device, VectorArtLibrary.LoadOrDefault(), _clock);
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
    public void InvalidateChunk_TheOldMeshStaysUntilTheNewOneIsBaked()
    {
        this.Frame(this.View(0f));
        long neighbour = Chunk2D.PackKey(1, 0);

        _renderer.InvalidateChunk(0, 0);

        _renderer.Meshes.Contains(Chunk2D.PackKey(0, 0)).Should().BeTrue();
        _renderer.Meshes.Contains(neighbour).Should().BeTrue();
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

    private void Frame(in RectangleF view)
    {
        _renderer.Prepare(_world, in view);
        Matrix4x4 projection = Matrix4x4.Identity;
        _renderer.Begin(in projection);
        foreach (Chunk2D chunk in _world.ActiveChunks)
        {
            _renderer.RenderChunk(chunk);
        }

        _renderer.End();
        _clock.Advance(TimeSpan.FromMilliseconds(16));
    }
}
