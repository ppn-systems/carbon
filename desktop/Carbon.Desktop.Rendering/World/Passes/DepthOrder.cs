// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;

namespace Carbon.Desktop.Rendering.World.Passes;

/// <summary>
/// The order, north to south, of everything that stands. The sort is not stable, so the keys go in in one order: props,
/// falling props, the hero, the dying, the others, then houses.
/// </summary>
internal sealed class DepthOrder
{
    private readonly List<DepthKey> _keys = new(2048);

    /// <summary>Gets the keys as they are now.</summary>
    public ReadOnlySpan<DepthKey> Keys => CollectionsMarshal.AsSpan(_keys);

    /// <summary>Starts a frame with the props and figures collected for it.</summary>
    public void Gather(PropsInView? props, FiguresInView? figures)
    {
        _keys.Clear();
        props?.AddDepths(this);
        figures?.AddDepths(this);
    }

    public void Add(in DepthKey key) => _keys.Add(key);

    /// <summary>A figure on the floor of a house whose roof shows lies under the whole of it.</summary>
    public void PutUnderRoofs(RoofCover cover)
    {
        Span<DepthKey> keys = CollectionsMarshal.AsSpan(_keys);
        for (int i = 0; i < keys.Length; i++)
        {
            DepthKey key = keys[i];
            if (key.Kind is DepthKind.LocalEntity or DepthKind.RemoteEntity or DepthKind.DyingMonster)
            {
                keys[i] = new DepthKey(cover.SortY(key.At, key.SortY), key.Kind, key.Index, key.At);
            }
        }
    }

    /// <summary>Gets the keys sorted north to south.</summary>
    public ReadOnlySpan<DepthKey> Sorted()
    {
        _keys.Sort();
        return this.Keys;
    }
}
