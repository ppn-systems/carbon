// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// What is remembered of each figure, kept as values under one id and forgotten together. A figure not seen for a while is
/// dropped, so steady-state frames do not allocate.
/// </summary>
internal sealed class FigureMemory
{
    private const float StaleTimeoutSeconds = 4f;
    private const float PruneIntervalSeconds = 1f;

    private readonly Dictionary<ulong, FigureRecord> _figures = new(64);
    private float _nextPruneTime;

    /// <summary>Gets the number of figures remembered.</summary>
    public int Count => _figures.Count;

    /// <summary>Gets the record of <paramref name="key"/>, a new one when unknown, and notes that it was seen.</summary>
    public ref FigureRecord Of(ulong key, float animTime)
    {
        ref FigureRecord record = ref CollectionsMarshal.GetValueRefOrAddDefault(_figures, key, out _);
        record.LastSeen = animTime;
        return ref record;
    }

    /// <summary>Gets the clip shown before the current one and the seconds since the switch.</summary>
    public (CompiledVectorAnimation? Before, float Since) Switched(ulong key, float animTime) =>
        _figures.TryGetValue(key, out FigureRecord record) ? record.Fade.Switched(animTime) : (null, 0f);

    /// <summary>Drops figures not drawn for a while (they left the area of interest).</summary>
    public void Prune(float animTime)
    {
        if (animTime < _nextPruneTime)
        {
            return;
        }

        _nextPruneTime = animTime + PruneIntervalSeconds;
        foreach (KeyValuePair<ulong, FigureRecord> entry in _figures)
        {
            if (animTime - entry.Value.LastSeen > StaleTimeoutSeconds)
            {
                _ = _figures.Remove(entry.Key);
            }
        }
    }
}
