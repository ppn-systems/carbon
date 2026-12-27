// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Draws the terrain from static chunk meshes, one draw call a chunk. <see cref="Prepare"/> bakes what the frame needs,
/// ahead of the view and within a time budget (<see cref="ChunkBakeQueue"/>), before the pass draws.
/// </summary>
public sealed class ChunkTerrainRenderer : IDisposable
{
    private const int ReportEvery = 64;

    /// <summary>A stretch of coast its foam breaks on.</summary>
    /// <param name="Centre">Tile centre in world pixels.</param>
    /// <param name="Seed">Stable per-spot seed.</param>
    /// <param name="Shore">The stretch of coast.</param>
    internal readonly record struct ShoreSpot(Vector2 Centre, int Seed, ShoreFoamSpot Shore);

    /// <summary>The lip of a waterfall: the curtain hangs CliffFaceHeight pixels below the edge A-B.</summary>
    public readonly record struct WaterfallEdge(Vector2 A, Vector2 B, int Seed);

    private readonly TerrainPass _pass;
    private readonly ChunkMeshBaker _baker;
    private readonly ChunkMeshStore _meshes = new();
    private readonly ChunkBakeStatistics _statistics = new();
    private readonly ChunkBakeQueue _queue;
    private ChunkWorld2D? _world;
    private ChunkRange _seen;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChunkTerrainRenderer"/> class.
    /// </summary>
    /// <param name="device">The graphics device used for GPU buffer allocation.</param>
    /// <param name="art">Optional vector art repository supplying biome &amp; structure <c>.cvg.json</c> blueprints.</param>
    /// <param name="clock">The clock of the bake budget; the system's when omitted.</param>
    public ChunkTerrainRenderer(IGraphicsDevice device, IVectorArtLibrary? art = null, TimeProvider? clock = null)
    {
        _baker = new ChunkMeshBaker(device, art);
        _pass = new TerrainPass(device);
        _queue = new ChunkBakeQueue(clock ?? TimeProvider.System, _meshes.Contains, this.IsLoaded);
    }

    /// <summary>Gets the baked chunks, for the animated overlays.</summary>
    internal ChunkMeshStore Meshes => _meshes;

    /// <summary>Gets what the bakes cost.</summary>
    internal ChunkBakeStatistics Statistics => _statistics;

    /// <summary>Gets or sets whether seams get patches and plants; a change bakes the chunks again.</summary>
    public bool DrawsSeamDetail
    {
        get => _baker.DrawsSeamDetail;
        set
        {
            if (_baker.DrawsSeamDetail != value)
            {
                _baker.DrawsSeamDetail = value;
                this.InvalidateAll();
            }
        }
    }

    /// <summary>Sets the wind that bends the baked grass, reeds and flower heads from the next <see cref="Begin"/> on.</summary>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="strength">The wind strength, 0 for still plants.</param>
    /// <param name="artPixel">World size of an art pixel, or 0 when the world is drawn at window resolution.</param>
    public void SetWind(float time, float strength, float artPixel) => _pass.SetWind(time, strength, artPixel);

    /// <summary>Sets what the weather has left on the ground from the next <see cref="Begin"/> on.</summary>
    internal void SetWeather(in GroundWeather ground, System.Numerics.Vector3 ambient, bool shines = true) =>
        _pass.SetWeather(in ground, ambient, shines);

    /// <summary>
    /// Bakes the chunks this frame needs: every chunk in view without a mesh, and within the budget those around it.
    /// </summary>
    /// <param name="world">Active chunk world streaming coordinator.</param>
    /// <param name="view">The visible part of the world.</param>
    public void Prepare(ChunkWorld2D world, in RectangleF view)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        _seen = ChunkRange.Seen(in view, world.TileSize);
        _queue.Plan(in _seen);
        while (_queue.TryTake(out ChunkBake bake))
        {
            (int x, int y) = Chunk2D.UnpackKey(bake.Key);
            if (!world.Chunks.TryGet(x, y, out Chunk2D? chunk))
            {
                continue;
            }

            long start = Stopwatch.GetTimestamp();
            _meshes.Put(bake.Key, _baker.Bake(chunk!, world));
            _queue.Forget(bake.Key);
            _statistics.Record(bake.Reason, Stopwatch.GetTimestamp() - start, _baker.VertexCount);
            if (_statistics.Count % ReportEvery == 0)
            {
                this.Report();
            }
        }
    }

    /// <summary>
    /// Begins the static chunk mesh rendering pass.
    /// Binds the terrain shader and sets the camera view-projection matrix.
    /// </summary>
    /// <param name="viewProjection">Camera view-projection transformation matrix.</param>
    public void Begin(in Matrix4x4 viewProjection) => _pass.Begin(in viewProjection);

    /// <summary>
    /// Draws a chunk's terrain in a single GPU draw call, as <see cref="Prepare"/> left it; a chunk outside the view it was
    /// given draws nothing.
    /// </summary>
    /// <param name="chunk">The active chunk to render.</param>
    public void RenderChunk(Chunk2D chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        if (!_pass.HasBegun)
        {
            throw new InvalidOperationException("ChunkTerrainRenderer.Begin must be called before RenderChunk.");
        }

        if (_seen.Contains(chunk.ChunkX, chunk.ChunkY))
        {
            _meshes.Draw(chunk.Key);
        }
    }

    /// <summary>
    /// Ends the static chunk mesh rendering pass.
    /// </summary>
    public void End() => _pass.End();

    /// <summary>
    /// Evicts and disposes static GPU meshes for chunks located beyond the specified eviction radius.
    /// </summary>
    /// <param name="centerChunkX">Current player center chunk X coordinate.</param>
    /// <param name="centerChunkY">Current player center chunk Y coordinate.</param>
    /// <param name="evictionRadius">Distance in chunks beyond which mesh buffers are freed.</param>
    public void EvictDistant(int centerChunkX, int centerChunkY, int evictionRadius)
    {
        foreach (long key in _meshes.EvictBeyond(centerChunkX, centerChunkY, evictionRadius))
        {
            _queue.Forget(key);
        }
    }

    /// <summary>
    /// A tile of the chunk changed: it and its 8 neighbours, whose bakes read it, are baked again. The old meshes are
    /// drawn until then; the chunk itself is baked in the next frame that shows it.
    /// </summary>
    /// <param name="chunkX">Modified chunk X coordinate.</param>
    /// <param name="chunkY">Modified chunk Y coordinate.</param>
    public void InvalidateChunk(int chunkX, int chunkY)
    {
        ChunkRange read = ChunkRange.Read(chunkX, chunkY);
        for (int y = read.MinY; y <= read.MaxY; y++)
        {
            for (int x = read.MinX; x <= read.MaxX; x++)
            {
                _queue.Outdated(x, y);
            }
        }

        _queue.Changed(chunkX, chunkY);
    }

    /// <summary>One chunk's picture is out of date, and no neighbour's.</summary>
    /// <param name="chunkX">Chunk X coordinate.</param>
    /// <param name="chunkY">Chunk Y coordinate.</param>
    /// <param name="ownTile">
    /// Whether a tile of the chunk itself changed: it is then baked in the next frame that shows it, else within the budget.
    /// </param>
    public void InvalidateMesh(int chunkX, int chunkY, bool ownTile = false)
    {
        if (ownTile)
        {
            _queue.Changed(chunkX, chunkY);
        }
        else
        {
            _queue.Outdated(chunkX, chunkY);
        }
    }

    /// <summary>
    /// Invalidates and disposes all cached chunk GPU meshes (e.g., after reseeding).
    /// </summary>
    public void InvalidateAll()
    {
        _meshes.Clear();
        _queue.Clear();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            this.Report();
            _meshes.Dispose();
            _pass.Dispose();
            _disposed = true;
        }
    }

    // The log line of what the bakes cost, every 64 bakes and at the end.
    private void Report()
    {
        if (_statistics.Count >= 2)
        {
            Console.WriteLine(
                $"[Terrain] {_statistics.Count} chunks baked: {_statistics.AverageMilliseconds:F2} ms and " +
                $"{_statistics.Vertices / _statistics.Count} vertices per chunk on average");
        }
    }

    private bool IsLoaded(long key)
    {
        (int x, int y) = Chunk2D.UnpackKey(key);
        return _world!.Chunks.TryGet(x, y, out _);
    }
}
