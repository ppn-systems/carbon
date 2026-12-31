// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

/// <summary>One mark of the World Map and the name that goes with it.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Rank">What it lies on.</param>
/// <param name="Position">Its true place on screen.</param>
/// <param name="Half">Half of the box it covers.</param>
internal readonly record struct MapMark(MapMarkKind Kind, MapMarkRank Rank, Vector2 Position, Vector2 Half)
{
    /// <summary>Gets the icon, actor or ping kind, by <see cref="Kind"/>.</summary>
    public byte Variant { get; init; }

    /// <summary>Gets whether a pin is being walked to.</summary>
    public bool IsRoute { get; init; }

    /// <summary>Gets whether a pin is chosen in the side panel.</summary>
    public bool IsChosen { get; init; }

    /// <summary>Gets the way an arrow points.</summary>
    public Vector2 Direction { get; init; }

    /// <summary>Gets the colour of a rim arrow.</summary>
    public ColorRgba Tint { get; init; }

    /// <summary>Gets the name, or <see langword="null"/> for a mark without one.</summary>
    public string? Name { get; init; }

    public ColorRgba NameColor { get; init; }

    public float NameScale { get; init; }

    /// <summary>Gets the box the mark covers.</summary>
    public RectangleF Box => new(this.Position.X - this.Half.X, this.Position.Y - this.Half.Y, this.Half.X * 2f, this.Half.Y * 2f);
}
