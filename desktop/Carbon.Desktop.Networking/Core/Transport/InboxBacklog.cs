// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Networking.Core.Transport;

/// <summary>
/// The news taken off the world inbox and not applied yet, in the order it was posted. A frame takes in only so many
/// chunk changes, the ones nearest the player first; a chunk whose change waits keeps everything said about it after that
/// change waiting with it. A move of the world (a zone transfer, a rejoin) takes all that came before it. Under the world
/// lock, but for <see cref="IsEmpty"/>, which the frame that drains reads.
/// </summary>
internal sealed class InboxBacklog
{
    /// <summary>The chunk changes one frame takes in: each replaces a chunk, which the same frame bakes again when shown.</summary>
    public const int ChunkChangesPerFrame = 2;

    private List<WorldInboxEvent> _waiting = new(64);
    private List<WorldInboxEvent> _held = new(64);

    // The chunks with a change that waits, and where in the list the first such change of each is.
    private readonly Dictionary<long, int> _firstHeld = new(32);
    private readonly HashSet<int> _picked = new(ChunkChangesPerFrame);
    private int _next;

    /// <summary>Gets whether nothing waits.</summary>
    public bool IsEmpty => _waiting.Count == 0;

    public void Add(in WorldInboxEvent evt) => _waiting.Add(evt);

    public void Clear()
    {
        _waiting.Clear();
        _firstHeld.Clear();
        _next = 0;
    }

    /// <summary>Gets the next event up to and including the latest move of the world, none of which waits.</summary>
    public bool TryTakeBeforeMove(out WorldInboxEvent evt)
    {
        for (int i = _next; i < _waiting.Count; i++)
        {
            if (_waiting[i].Kind is WorldInboxEventKind.ZoneTransfer or WorldInboxEventKind.RebuildForRejoin)
            {
                evt = _waiting[_next++];
                return true;
            }
        }

        evt = default;
        return false;
    }

    /// <summary>Gets whether something of what is left is the server's answer about a chunk of this world.</summary>
    /// <param name="generation">The world generation now.</param>
    public bool HasAnswer(int generation)
    {
        for (int i = _next; i < _waiting.Count; i++)
        {
            WorldInboxEvent evt = _waiting[i];
            if (IsChange(in evt, generation) ||
                (evt.Kind == WorldInboxEventKind.ChunkAnswered && (evt.WorldGeneration == 0 || evt.WorldGeneration == generation)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Decides which of the chunk changes left this frame takes.</summary>
    /// <param name="centre">The player's chunk.</param>
    /// <param name="generation">The world generation now; a change of another one is dropped and costs nothing.</param>
    /// <param name="everything">Whether this frame takes all there is (the first answers about a world).</param>
    public void Choose((int X, int Y) centre, int generation, bool everything)
    {
        _firstHeld.Clear();
        _picked.Clear();
        if (everything)
        {
            return;
        }

        while (_picked.Count < ChunkChangesPerFrame)
        {
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int i = _next; i < _waiting.Count; i++)
            {
                WorldInboxEvent evt = _waiting[i];
                if (!IsChange(in evt, generation) || _picked.Contains(i))
                {
                    continue;
                }

                // Equally near ones go in the order they came, so the changes of one chunk are never passed over.
                int distance = Math.Max(Math.Abs(evt.TileX - centre.X), Math.Abs(evt.TileY - centre.Y));
                if (distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            if (best < 0)
            {
                return;
            }

            _ = _picked.Add(best);
        }

        for (int i = _next; i < _waiting.Count; i++)
        {
            WorldInboxEvent evt = _waiting[i];
            if (IsChange(in evt, generation) && !_picked.Contains(i))
            {
                _ = _firstHeld.TryAdd(ChunkOf(in evt), i);
            }
        }
    }

    /// <summary>Gets the next event this frame applies; those that wait stay for the frames after.</summary>
    public bool TryTake(out WorldInboxEvent evt)
    {
        while (_next < _waiting.Count)
        {
            int at = _next++;
            evt = _waiting[at];
            if (_firstHeld.Count == 0 || !_firstHeld.TryGetValue(ChunkOf(in evt), out int first) || at < first)
            {
                return true;
            }

            _held.Add(evt);
        }

        (_waiting, _held) = (_held, _waiting);
        _held.Clear();
        _firstHeld.Clear();
        _next = 0;
        evt = default;
        return false;
    }

    private static bool IsChange(in WorldInboxEvent evt, int generation) =>
        evt.Kind == WorldInboxEventKind.ImportChunkDelta && (evt.WorldGeneration == 0 || evt.WorldGeneration == generation);

    // Changes and answers name their chunk, the pushes a tile of it; a move of the world is never asked here.
    private static long ChunkOf(in WorldInboxEvent evt)
    {
        if (evt.Kind is WorldInboxEventKind.ImportChunkDelta or WorldInboxEventKind.ChunkAnswered)
        {
            return Chunk2D.PackKey(evt.TileX, evt.TileY);
        }

        (int x, int y) = evt.Kind == WorldInboxEventKind.ConstructionMarker
            ? (evt.Marker.AnchorX, evt.Marker.AnchorY)
            : (evt.TileX, evt.TileY);
        return Chunk2D.PackKey(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
    }
}
