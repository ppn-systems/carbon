// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Carbon.Desktop.VectorArt;

/// <summary>
/// Hybrid sparse lookup table pairing an <c>O(1)</c> flat array for low built-in IDs with a lazily allocated
/// overflow dictionary for modded high IDs (ADR-069).
/// </summary>
internal sealed class DenseArtTable<TAsset>
    where TAsset : class
{
    private readonly TAsset?[] _dense;
    private Dictionary<uint, TAsset>? _overflow;

    public DenseArtTable(int denseCapacity) => _dense = new TAsset?[denseCapacity];

    public int Count { get; private set; }

    public void Set(uint id, TAsset asset)
    {
        if (id < (uint)_dense.Length)
        {
            if (_dense[id] is null)
            {
                this.Count++;
            }

            _dense[id] = asset;
            return;
        }

        _overflow ??= [];
        if (!_overflow.ContainsKey(id))
        {
            this.Count++;
        }

        _overflow[id] = asset;
    }

    public bool TryGet(uint id, [NotNullWhen(true)] out TAsset? asset)
    {
        if (id < (uint)_dense.Length && _dense[id] is { } found)
        {
            asset = found;
            return true;
        }

        if (_overflow is not null && _overflow.TryGetValue(id, out asset))
        {
            return true;
        }

        asset = null;
        return false;
    }
}
