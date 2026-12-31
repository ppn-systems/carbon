// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.World.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.World.Chunks;

/// <summary>
/// What surrounds the player: the ring of loaded chunks, the generated sites in it, the building sites around and the
/// changes still to be asked for. Every member but <see cref="AskMissingAround"/> and <see cref="AskAroundAsync"/> runs
/// under the world lock.
/// </summary>
internal sealed class ChunkSurroundings
{
    private readonly ReplicatedWorld _world;
    private readonly ChunkRingStreamer _ring;
    private readonly LocalAvatar _avatar;
    private readonly ConstructionSession _construction;
    private readonly ChunkDeltaFetch _fetch;
    private readonly HashSet<long> _touchedSiteChunksScratch = new(4);
    private GeneratedSiteStreamer? _sites;

    public ChunkSurroundings(
        ReplicatedWorld world, ChunkRingStreamer ring, LocalAvatar avatar, ConstructionSession construction, ChunkDeltaFetch fetch)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _ring = ring ?? throw new ArgumentNullException(nameof(ring));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _construction = construction ?? throw new ArgumentNullException(nameof(construction));
        _fetch = fetch ?? throw new ArgumentNullException(nameof(fetch));
    }

    /// <summary>
    /// Takes a world just built: the building sites of the last one are forgotten, and its cave mouths and balloons appear
    /// as the ring reaches them.
    /// </summary>
    public void BeginLocked(ChunkWorld2D world)
    {
        _construction.ClearLocked();

        // The world left behind keeps nothing made ahead for us (ADR-214).
        _ring.World?.ReleaseStream(0);
        _sites = new GeneratedSiteStreamer(world);
    }

    /// <summary>Streams the chunks around <paramref name="pos"/> as the player moves, and asks for their changes.</summary>
    public void FollowLocked(Vector2 pos)
    {
        if (_ring.Follow(_world.ChunkWorld!, pos))
        {
            this.MaterializeSitesLocked();
        }

        _construction.FollowLocked(this.ChunkOf(pos.X), this.ChunkOf(pos.Y));
        this.AskMissingAround(pos);
    }

    /// <summary>Loads everything around where the player entered or rejoined.</summary>
    public void RecentreLocked(Vector2 pos)
    {
        _construction.ForgetDeconstructionsLocked();
        _ring.Recentre(_world.ChunkWorld!, pos);
        _world.TakeAllNextLocked();
        this.MaterializeSitesLocked();
    }

    /// <summary>Gets the chunk the player was streamed around last.</summary>
    public (int X, int Y) Centre => (_ring.CentreX, _ring.CentreY);

    /// <summary>Asks for the changes of the chunks around <paramref name="pos"/> that are not asked for yet.</summary>
    public void AskMissingAround(Vector2 pos)
    {
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        int count = this.CollectMissing(pos, keys);
        for (int i = 0; i < count; i++)
        {
            (int cx, int cy) = Chunk2D.UnpackKey(keys[i]);
            _ = _fetch.AskAsync(cx, cy);
        }
    }

    /// <summary>
    /// As <see cref="AskMissingAround"/>, for who has to wait: the task ends once each request has its answer, which is then
    /// queued for the frame, or has failed.
    /// </summary>
    public Task AskAroundAsync(Vector2 pos)
    {
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        int count = this.CollectMissing(pos, keys);
        Task[] asked = new Task[count];
        for (int i = 0; i < count; i++)
        {
            (int cx, int cy) = Chunk2D.UnpackKey(keys[i]);
            asked[i] = _fetch.AskAsync(cx, cy);
        }

        return Task.WhenAll(asked);
    }

    private int CollectMissing(Vector2 pos, Span<long> keys) =>
        _fetch.CanAsk ? _fetch.Requests.Collect(this.ChunkOf(pos.X), this.ChunkOf(pos.Y), ChunkDeltaFetch.NowSeconds(), keys) : 0;

    /// <summary>Forgets the streamed world.</summary>
    public void ResetLocked()
    {
        _fetch.Requests.Reset();
        _sites = null;
        _ring.World?.ReleaseStream(0);
        _ring.Reset();
    }

    private int ChunkOf(float position) => Chunk2D.ToChunkCoord((int)MathF.Floor(position / _avatar.TileSize));

    private void MaterializeSitesLocked()
    {
        _touchedSiteChunksScratch.Clear();
        int placed = _sites?.EnsureAround(_ring.CentreX, _ring.CentreY, ChunkRingStreamer.LoadRadius, _touchedSiteChunksScratch) ?? 0;
        if (placed <= 0)
        {
            return;
        }

        foreach (long packedKey in _touchedSiteChunksScratch)
        {
            (int dirtyCx, int dirtyCy) = Chunk2D.UnpackKey(packedKey);
            _world.Changed.AddWhole(dirtyCx, dirtyCy);
        }
    }
}
