// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// What surrounds the player: the ring of loaded chunks, the cave portals in it, the building sites around and the
/// changes still to be asked for. Every member but <see cref="AskMissingAround"/> runs under the world lock.
/// </summary>
internal sealed class ChunkSurroundings
{
    private readonly ReplicatedWorld _world;
    private readonly ChunkRingStreamer _ring;
    private readonly LocalAvatar _avatar;
    private readonly ConstructionSession _construction;
    private readonly ChunkDeltaFetch _fetch;
    private readonly HashSet<long> _touchedCaveChunksScratch = new(4);
    private CavePortalStreamer? _cavePortals;

    public ChunkSurroundings(
        ReplicatedWorld world, ChunkRingStreamer ring, LocalAvatar avatar, ConstructionSession construction, ChunkDeltaFetch fetch)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _ring = ring ?? throw new ArgumentNullException(nameof(ring));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _construction = construction ?? throw new ArgumentNullException(nameof(construction));
        _fetch = fetch ?? throw new ArgumentNullException(nameof(fetch));
    }

    /// <summary>Takes a world just built: its caves open as the ring reaches them.</summary>
    public void BeginLocked(ChunkWorld2D world) => _cavePortals = new CavePortalStreamer(world);

    /// <summary>Streams the chunks around <paramref name="pos"/> as the player moves, and asks for their changes.</summary>
    public void FollowLocked(Vector2 pos)
    {
        if (_ring.Follow(_world.ChunkWorld!, pos))
        {
            this.MaterializeCavePortalsLocked();
        }

        _construction.FollowLocked(this.ChunkOf(pos.X), this.ChunkOf(pos.Y));
        this.AskMissingAround(pos);
    }

    /// <summary>Loads everything around where the player entered or rejoined.</summary>
    public void RecentreLocked(Vector2 pos)
    {
        _construction.ForgetDeconstructionsLocked();
        _ring.Recentre(_world.ChunkWorld!, pos);
        this.MaterializeCavePortalsLocked();
    }

    /// <summary>Asks for the changes of the chunks around <paramref name="pos"/> that are not asked for yet.</summary>
    public void AskMissingAround(Vector2 pos)
    {
        if (!_fetch.CanAsk)
        {
            return;
        }

        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        int count = _fetch.Requests.Collect(this.ChunkOf(pos.X), this.ChunkOf(pos.Y), ChunkDeltaFetch.NowSeconds(), keys);
        for (int i = 0; i < count; i++)
        {
            (int cx, int cy) = Chunk2D.UnpackKey(keys[i]);
            _fetch.Ask(cx, cy);
        }
    }

    /// <summary>Forgets the streamed world.</summary>
    public void ResetLocked()
    {
        _fetch.Requests.Reset();
        _cavePortals = null;
        _ring.Reset();
    }

    private int ChunkOf(float position) => Chunk2D.ToChunkCoord((int)MathF.Floor(position / _avatar.TileSize));

    private void MaterializeCavePortalsLocked()
    {
        _touchedCaveChunksScratch.Clear();
        int placed = _cavePortals?.EnsureAroundChunkRadius(_ring.CentreX, _ring.CentreY, ChunkRingStreamer.LoadRadius, _touchedCaveChunksScratch) ?? 0;
        if (placed <= 0)
        {
            return;
        }

        foreach (long packedKey in _touchedCaveChunksScratch)
        {
            (int dirtyCx, int dirtyCy) = Chunk2D.UnpackKey(packedKey);
            _world.Changed.AddWhole(dirtyCx, dirtyCy);
        }
    }
}
