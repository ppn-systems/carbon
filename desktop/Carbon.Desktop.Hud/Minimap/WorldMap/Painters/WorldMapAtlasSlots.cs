// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Painters;

/// <summary>
/// What each slot of the World Map's terrain atlas holds: which chunk, baked which time and composed with which explored
/// neighbours and marked places. Composes and uploads the pictures that are missing or stale, nearest to the middle of the view first.
/// </summary>
internal sealed class WorldMapAtlasSlots
{
    /// <summary>Chunk slots per atlas axis.</summary>
    public const int RingSize = 64;

    /// <summary>Pictures composed and uploaded per frame.</summary>
    public const int MaxUploadsPerFrame = 16;

    private const long NoChunk = long.MinValue;

    private readonly long[] _keys = new long[RingSize * RingSize];
    private readonly int[] _versions = new int[RingSize * RingSize];
    private readonly ExploredNeighbours[] _neighbours = new ExploredNeighbours[RingSize * RingSize];
    private readonly int[] _placeCounts = new int[RingSize * RingSize];
    private readonly ulong[] _placeStamps = new ulong[RingSize * RingSize];
    private readonly MapLandmark[] _near = new MapLandmark[32];
    private readonly byte[] _picture = new byte[ChunkPicture.PixelByteCount];
    private object? _boundWorld;
    private int _boundMapVersion = -1;

    public WorldMapAtlasSlots() => this.Clear();

    /// <summary>Forgets every slot (another world or map, or a new texture).</summary>
    public void Clear() => Array.Fill(_keys, NoChunk);

    /// <summary>Gets whether chunk <c>(chunkX, chunkY)</c> has a picture in its slot.</summary>
    public bool Holds(int chunkX, int chunkY, out int slotX, out int slotY)
    {
        slotX = chunkX & (RingSize - 1);
        slotY = chunkY & (RingSize - 1);
        return _keys[(slotY * RingSize) + slotX] == Chunk2D.PackKey(chunkX, chunkY);
    }

    /// <summary>Composes and uploads what the view needs, at most <see cref="MaxUploadsPerFrame"/> pictures.</summary>
    /// <returns>The number of pictures uploaded.</returns>
    public int Prepare(ExploredChunks chunks, object? liveWorld, in WorldMapView view, IMinimapTextureSink sink)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        ArgumentNullException.ThrowIfNull(sink);
        if (!ReferenceEquals(_boundWorld, liveWorld) || _boundMapVersion != chunks.BindVersion)
        {
            this.Clear();
            _boundWorld = liveWorld;
            _boundMapVersion = chunks.BindVersion;
        }

        (int minX, int minY, int maxX, int maxY) = view.VisibleChunks();
        int centreX = Math.Clamp(Chunk2D.ToChunkCoord((int)MathF.Floor(view.CenterTileX)), minX, maxX);
        int centreY = Math.Clamp(Chunk2D.ToChunkCoord((int)MathF.Floor(view.CenterTileY)), minY, maxY);
        int reach = Math.Max(Math.Max(centreX - minX, maxX - centreX), Math.Max(centreY - minY, maxY - centreY));
        int uploaded = 0;

        // Square rings outward from the middle of the view.
        for (int ring = 0; ring <= reach && uploaded < MaxUploadsPerFrame; ring++)
        {
            for (int cy = Math.Max(minY, centreY - ring); cy <= Math.Min(maxY, centreY + ring) && uploaded < MaxUploadsPerFrame; cy++)
            {
                bool edgeRow = Math.Abs(cy - centreY) == ring;
                int step = edgeRow || ring == 0 ? 1 : ring * 2;
                for (int cx = centreX - ring; cx <= centreX + ring && uploaded < MaxUploadsPerFrame; cx += step)
                {
                    if (cx >= minX && cx <= maxX && this.Refresh(chunks, cx, cy, sink))
                    {
                        uploaded++;
                    }
                }
            }
        }

        return uploaded;
    }

    private bool Refresh(ExploredChunks chunks, int chunkX, int chunkY, IMinimapTextureSink sink)
    {
        if (!chunks.TryGetSnapshot(chunkX, chunkY, out ExploredChunkSnapshot? snapshot) || snapshot is null)
        {
            return false;
        }

        int slotX = chunkX & (RingSize - 1);
        int slotY = chunkY & (RingSize - 1);
        int slot = (slotY * RingSize) + slotX;
        long key = Chunk2D.PackKey(chunkX, chunkY);
        ExploredNeighbours neighbours = chunks.ExploredAround(chunkX, chunkY);
        bool held = _keys[slot] == key && _versions[slot] == snapshot.BakeVersion && _neighbours[slot] == neighbours;
        int places = chunks.Landmarks.Count;
        if (held && _placeCounts[slot] == places)
        {
            return false;
        }

        // Places only matter where the paint ends; they are looked for again when one was found anywhere.
        int near = neighbours == ExploredNeighbours.All ? 0 : PlaceClearance.Gather(chunks.Landmarks, chunkX, chunkY, _near);
        ulong stamp = Stamp(_near.AsSpan(0, near));
        _placeCounts[slot] = places;
        if (held && _placeStamps[slot] == stamp)
        {
            return false;
        }

        ChunkPicture.Compose(
            new ChunkGround(snapshot.RgbaPixels, snapshot.Biomes, chunkX, chunkY, neighbours, _near.AsSpan(0, near)), _picture);
        sink.UploadChunk(slotX, slotY, _picture);
        _keys[slot] = key;
        _versions[slot] = snapshot.BakeVersion;
        _neighbours[slot] = neighbours;
        _placeStamps[slot] = stamp;
        return true;
    }

    private static ulong Stamp(ReadOnlySpan<MapLandmark> places)
    {
        ulong stamp = (ulong)places.Length;
        for (int i = 0; i < places.Length; i++)
        {
            stamp = unchecked((stamp * 0x100000001B3UL) ^ (ulong)Chunk2D.PackKey(places[i].TileX, places[i].TileY));
        }

        return stamp;
    }
}
