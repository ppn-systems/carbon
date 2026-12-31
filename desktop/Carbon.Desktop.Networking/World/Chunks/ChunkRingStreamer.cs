// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.World.Chunks;

/// <summary>
/// Keeps the chunks around the player loaded without generating a whole row in one frame. Everything within
/// <see cref="RequiredRadius"/> (the view and what movement and collision reach) is loaded at once; the rest of
/// <see cref="LoadRadius"/> follows one chunk a frame, nearest first. A new world or a jump loads it all at once.
/// Called under the session's world gate.
/// </summary>
internal sealed class ChunkRingStreamer
{
    /// <summary>Chunks around the player's chunk that are never missing.</summary>
    public const int RequiredRadius = 3;

    /// <summary>Chunks around the player's chunk that are loaded once the frames have caught up.</summary>
    public const int LoadRadius = 4;

    /// <summary>Chunks farther than this are recycled.</summary>
    public const int EvictionRadius = 7;

    private const int EntryEvictionRadius = 8;

    private ChunkWorld2D? _world;
    private int _centreX;
    private int _centreY;
    private bool _filling;

    /// <summary>Gets the world streamed last, or <see langword="null"/> before the first.</summary>
    public ChunkWorld2D? World => _world;

    /// <summary>Gets the chunk X streamed around last (read by request completions off the frame).</summary>
    public int CentreX => Volatile.Read(ref _centreX);

    /// <summary>Gets the chunk Y streamed around last.</summary>
    public int CentreY => Volatile.Read(ref _centreY);

    /// <summary>Follows the player for one frame.</summary>
    /// <returns>Whether the player's chunk (or the world) changed.</returns>
    public bool Follow(ChunkWorld2D world, Vector2 position)
    {
        int chunkX = ChunkCoord(position.X, world.TileSize);
        int chunkY = ChunkCoord(position.Y, world.TileSize);
        bool moved = !ReferenceEquals(_world, world) || _centreX != chunkX || _centreY != chunkY;
        if (moved)
        {
            bool isStep = ReferenceEquals(_world, world) && Math.Abs(chunkX - _centreX) <= 1 && Math.Abs(chunkY - _centreY) <= 1;
            if (isStep)
            {
                // Rivers are prepared as far ahead as when the whole ring loaded here.
                world.Generator.PrewarmHydrology(
                    (chunkX * Chunk2D.Size) + (Chunk2D.Size / 2),
                    (chunkY * Chunk2D.Size) + (Chunk2D.Size / 2),
                    (LoadRadius + 8) * Chunk2D.Size);
                this.Stream(world, position, RequiredRadius, EvictionRadius);
                _filling = true;
            }
            else
            {
                this.Stream(world, position, LoadRadius, EvictionRadius);
            }
        }

        if (_filling)
        {
            _filling = this.LoadNearestMissing(world, position);
        }

        return moved;
    }

    /// <summary>Loads everything around <paramref name="position"/> at once (entering or rejoining a world).</summary>
    public void Recentre(ChunkWorld2D world, Vector2 position) => this.Stream(world, position, LoadRadius, EntryEvictionRadius);

    /// <summary>Forgets the streamed world.</summary>
    public void Reset()
    {
        _world = null;
        _filling = false;
    }

    private static int ChunkCoord(float worldPosition, float tileSize) => Chunk2D.ToChunkCoord((int)MathF.Floor(worldPosition / tileSize));

    // Generates the missing chunk of the load radius nearest to the player; false when none is missing.
    private bool LoadNearestMissing(ChunkWorld2D world, Vector2 position)
    {
        float chunkSpan = Chunk2D.Size * world.TileSize;
        float nearest = float.MaxValue;
        (int X, int Y) next = default;
        int missing = 0;
        for (int y = _centreY - LoadRadius; y <= _centreY + LoadRadius; y++)
        {
            for (int x = _centreX - LoadRadius; x <= _centreX + LoadRadius; x++)
            {
                if (world.Chunks.TryGet(x, y, out _))
                {
                    continue;
                }

                missing++;
                float distance = Vector2.DistanceSquared(position, new Vector2((x + 0.5f) * chunkSpan, (y + 0.5f) * chunkSpan));
                if (distance < nearest)
                {
                    nearest = distance;
                    next = (x, y);
                }
            }
        }

        if (missing > 0)
        {
            _ = world.Chunks.GetOrCreate(next.X, next.Y);
        }

        return missing > 1;
    }

    private void Stream(ChunkWorld2D world, Vector2 position, int radius, int evictionRadius)
    {
        world.UpdateAroundPosition(position, radius, evictionRadius, fillRadius: LoadRadius);
        _world = world;
        Volatile.Write(ref _centreX, ChunkCoord(position.X, world.TileSize));
        Volatile.Write(ref _centreY, ChunkCoord(position.Y, world.TileSize));
        _filling = false;
    }
}
