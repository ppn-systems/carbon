// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>The place of a crown in the order they are drawn in.</summary>
internal readonly struct CanopyKey : IComparable<CanopyKey>
{
    public readonly float SortY;
    public readonly int Index;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public CanopyKey(float sortY, int index)
    {
        this.SortY = sortY;
        this.Index = index;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int CompareTo(CanopyKey other) => this.SortY.CompareTo(other.SortY);
}
