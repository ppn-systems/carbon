// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Networking.World.Chunks;

/// <summary>
/// Which chunk deltas the client has asked the server for, around the local player (the ring of <see cref="Radius"/>
/// chunks). Called from the frame (<see cref="Collect(int, int, double, Span{long})"/>) and from request completions
/// (<see cref="Completed(long, ChunkRequestOutcome, double)"/>). Requests go out nearest-first when the player's
/// chunk changes; failed requests enter a short cooldown so they retry even while the player stays in the same chunk.
/// A chunk that leaves the ring is asked again when it returns, with the revision last received, so the server answers
/// with a delta only when the chunk changed meanwhile.
/// </summary>
internal sealed class ChunkDeltaRequests
{
    /// <summary>Chunks requested around the player's chunk, on each axis (the server's stream radius).</summary>
    public const int Radius = 2;

    /// <summary>Cooldown in seconds before a failed chunk delta request is retried while standing in the same chunk.</summary>
    public const double FailedRetryDelaySeconds = 1.0;

    /// <summary>The most chunks one <see cref="Collect(int, int, double, Span{long})"/> can return.</summary>
    public const int MaxPerCollect = ((2 * Radius) + 1) * ((2 * Radius) + 1);

    private readonly Lock _gate = new();
    private readonly HashSet<long> _requested = [];
    private readonly Dictionary<long, double> _retryAfter = [];
    private readonly Dictionary<long, long> _issuedAtCenter = [];
    private readonly Dictionary<long, uint> _revisions = [];
    private readonly List<long> _leftScratch = [];
    private long _center = long.MinValue;
    private int _retryCount;

    /// <summary>
    /// Collects missing or retry-ready chunk keys around (<paramref name="centerChunkX"/>, <paramref name="centerChunkY"/>)
    /// nearest-first into <paramref name="output"/> without considering timed retries.
    /// </summary>
    internal int Collect(int centerChunkX, int centerChunkY, Span<long> output) =>
        this.Collect(centerChunkX, centerChunkY, nowSeconds: 0d, output);

    /// <summary>
    /// Collects chunk keys around (<paramref name="centerChunkX"/>, <paramref name="centerChunkY"/>) nearest-first into
    /// <paramref name="output"/>: all unrequested chunks when the player's chunk changed, plus any previously failed
    /// chunks in range whose retry cooldown has elapsed by <paramref name="nowSeconds"/>.
    /// </summary>
    /// <param name="centerChunkX">The player's chunk X.</param>
    /// <param name="centerChunkY">The player's chunk Y.</param>
    /// <param name="nowSeconds">Monotonic current time in seconds.</param>
    /// <param name="output">At least <see cref="MaxPerCollect"/> keys.</param>
    /// <returns>How many keys were written.</returns>
    public int Collect(int centerChunkX, int centerChunkY, double nowSeconds, Span<long> output)
    {
        int count = 0;
        long center = Chunk2D.PackKey(centerChunkX, centerChunkY);
        if (center == Volatile.Read(ref _center) && Volatile.Read(ref _retryCount) == 0)
        {
            return 0;
        }

        lock (_gate)
        {
            bool centerChanged = center != _center;
            if (!centerChanged && _retryAfter.Count == 0)
            {
                return 0;
            }

            Volatile.Write(ref _center, center);
            if (centerChanged)
            {
                this.ForgetOutsideRingLocked(centerChunkX, centerChunkY);
            }

            for (int ring = 0; ring <= Radius; ring++)
            {
                for (int dy = -ring; dy <= ring; dy++)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                        {
                            continue;
                        }

                        long key = Chunk2D.PackKey(centerChunkX + dx, centerChunkY + dy);
                        if (centerChanged)
                        {
                            if (_requested.Add(key))
                            {
                                _ = _retryAfter.Remove(key);
                                _issuedAtCenter[key] = center;
                                output[count++] = key;
                            }
                        }
                        else if (_retryAfter.TryGetValue(key, out double retryAt) &&
                            retryAt <= nowSeconds &&
                            _requested.Add(key))
                        {
                            _ = _retryAfter.Remove(key);
                            _issuedAtCenter[key] = center;
                            output[count++] = key;
                        }
                    }
                }
            }

            Volatile.Write(ref _retryCount, _retryAfter.Count);
        }

        return count;
    }

    /// <summary>
    /// Gets the server's revision of the chunk's last received delta, or zero when none was. The client's own copy counts
    /// the changes that arrived live differently, so its revision is not this one.
    /// </summary>
    public uint KnownRevision(long key)
    {
        lock (_gate)
        {
            return _revisions.GetValueOrDefault(key);
        }
    }

    /// <summary>Remembers the server's revision of a delta just received.</summary>
    public void Received(long key, uint revision)
    {
        lock (_gate)
        {
            _revisions[key] = revision;
        }
    }

    /// <summary>
    /// Records completion of a chunk delta request at time zero.
    /// </summary>
    internal void Completed(long key, ChunkRequestOutcome outcome) =>
        this.Completed(key, outcome, nowSeconds: 0d);

    /// <summary>
    /// Records completion of a chunk delta request. A request that succeeded stays marked loaded while the chunk is in
    /// the ring; one that returned no delta is asked again on the next chunk change; one that failed is eligible for
    /// retry after <see cref="FailedRetryDelaySeconds"/> even within the same chunk.
    /// </summary>
    /// <param name="key">The chunk's packed key.</param>
    /// <param name="outcome">How it ended.</param>
    /// <param name="nowSeconds">Monotonic current time in seconds.</param>
    public void Completed(long key, ChunkRequestOutcome outcome, double nowSeconds)
    {
        lock (_gate)
        {
            bool hadIssued = _issuedAtCenter.Remove(key, out long issuedCenter);
            if (outcome == ChunkRequestOutcome.Delta)
            {
                _ = _retryAfter.Remove(key);
                Volatile.Write(ref _retryCount, _retryAfter.Count);
                return;
            }

            _ = _requested.Remove(key);
            if (outcome == ChunkRequestOutcome.Failed)
            {
                _retryAfter[key] = nowSeconds + FailedRetryDelaySeconds;
            }
            else if (hadIssued && _center != long.MinValue && issuedCenter != _center)
            {
                // Player moved while this request was in flight; re-ask immediately if the chunk is still in range.
                (int keyCx, int keyCy) = Chunk2D.UnpackKey(key);
                (int curCx, int curCy) = Chunk2D.UnpackKey(_center);
                if (Math.Abs(keyCx - curCx) <= Radius && Math.Abs(keyCy - curCy) <= Radius)
                {
                    _retryAfter[key] = nowSeconds;
                }
                else
                {
                    _ = _retryAfter.Remove(key);
                }
            }
            else
            {
                _ = _retryAfter.Remove(key);
            }

            Volatile.Write(ref _retryCount, _retryAfter.Count);
        }
    }

    /// <summary>Forgets every request and scheduled retry (a new world or a reconnect).</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _requested.Clear();
            _retryAfter.Clear();
            _issuedAtCenter.Clear();
            _revisions.Clear();
            Volatile.Write(ref _center, long.MinValue);
            Volatile.Write(ref _retryCount, 0);
        }
    }

    // Call under _gate. Changes stop arriving live some way past the ring, so a chunk that left it is asked again.
    private void ForgetOutsideRingLocked(int centerChunkX, int centerChunkY)
    {
        _leftScratch.Clear();
        foreach (long key in _requested)
        {
            (int cx, int cy) = Chunk2D.UnpackKey(key);
            if (Math.Abs(cx - centerChunkX) > Radius || Math.Abs(cy - centerChunkY) > Radius)
            {
                _leftScratch.Add(key);
            }
        }

        for (int i = 0; i < _leftScratch.Count; i++)
        {
            _ = _requested.Remove(_leftScratch[i]);
        }
    }
}
