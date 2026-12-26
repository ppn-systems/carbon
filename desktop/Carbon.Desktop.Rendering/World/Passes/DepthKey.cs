// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Carbon.Desktop.Rendering.World.Passes;

/// <summary>One thing that stands: how far south it stands, what it is, and which of its kind.</summary>
internal readonly struct DepthKey : IComparable<DepthKey>
{
    public readonly float SortY;
    public readonly int Index;
    public readonly DepthKind Kind;

    /// <summary>Where a figure stands on the ground; only figures lie under roofs.</summary>
    public readonly Vector2 At;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DepthKey(float sortY, DepthKind kind, int index, Vector2 at = default)
    {
        this.SortY = sortY;
        this.Kind = kind;
        this.Index = index;
        this.At = at;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int CompareTo(DepthKey other) => this.SortY.CompareTo(other.SortY);
}
