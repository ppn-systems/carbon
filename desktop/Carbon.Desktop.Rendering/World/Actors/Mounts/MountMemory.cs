// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>What is remembered of a rider's animal: which mount was seen and how clear of the ground it was.</summary>
internal sealed class MountMemory
{
    private const float SeenSeconds = 0.5f;
    private const float StaleTimeoutSeconds = 4f;
    private const float PruneIntervalSeconds = 1f;

    private readonly Dictionary<ulong, Entry> _riders = new(16);
    private float _nextPruneTime;

    /// <summary>Notes how clear of the ground the animal under <paramref name="key"/> is this frame, 0 to 1.</summary>
    public void NoteFlight(ulong key, float share, float animTime)
    {
        ref Entry entry = ref CollectionsMarshal.GetValueRefOrAddDefault(_riders, key, out _);
        entry.Flight = share;
        entry.LastSeen = animTime;
    }

    /// <summary>Gets the share noted by <see cref="NoteFlight"/> last, 0 for one never noted.</summary>
    public float Flight(ulong key) => _riders.TryGetValue(key, out Entry entry) ? entry.Flight : 0f;

    /// <summary>Notes which mount item <paramref name="rider"/> rides this frame and returns the one noted before.</summary>
    /// <param name="rider">The rider's key.</param>
    /// <param name="mount">The mount item, 0 on foot.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    /// <param name="seen">Whether the rider was on screen a moment ago, so a difference is a change that happened.</param>
    public uint Observe(ulong rider, uint mount, float animTime, out bool seen)
    {
        ref Entry entry = ref CollectionsMarshal.GetValueRefOrAddDefault(_riders, rider, out _);
        uint before = entry.Mount;
        seen = entry.HasMount && animTime - entry.LastSeen < SeenSeconds;
        entry.HasMount = true;
        entry.Mount = mount;
        entry.LastSeen = animTime;
        return before;
    }

    /// <summary>Forgets riders that left view.</summary>
    public void Prune(float animTime)
    {
        if (animTime < _nextPruneTime)
        {
            return;
        }

        _nextPruneTime = animTime + PruneIntervalSeconds;
        foreach (KeyValuePair<ulong, Entry> rider in _riders)
        {
            if (animTime - rider.Value.LastSeen > StaleTimeoutSeconds)
            {
                _ = _riders.Remove(rider.Key);
            }
        }
    }

    private struct Entry
    {
        public uint Mount;
        public bool HasMount;
        public float Flight;
        public float LastSeen;
    }
}
