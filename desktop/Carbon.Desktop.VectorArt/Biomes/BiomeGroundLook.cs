// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Biomes;

/// <summary>How the ground of a biome looks: its colours, its surface field and the decals scattered on it.</summary>
public sealed class BiomeGroundLook
{
    /// <summary>Initializes the look; a blueprint without a surface takes one mixed from the ground colour.</summary>
    public BiomeGroundLook(ColorRgba color, ColorRgba minimapColor, BiomeSurfaceStyle? surface = null, BiomeDecalLayer[]? decalLayers = null)
    {
        this.Color = color;
        this.MinimapColor = minimapColor;
        this.Surface = surface ?? BiomeSurfaceStyle.FromGround(new Vector3(color.R, color.G, color.B));
        this.DecalLayers = decalLayers ?? BiomeDecalLayer.None;
    }

    /// <summary>Base tile ground color.</summary>
    public ColorRgba Color { get; }

    /// <summary>Minimap radar swatch color.</summary>
    public ColorRgba MinimapColor { get; }

    /// <summary>Gets the ground colour field (the blueprint's <c>surface</c> block).</summary>
    public BiomeSurfaceStyle Surface { get; }

    /// <summary>Gets the scattered ground decal layers (the blueprint's <c>decals</c> list).</summary>
    public BiomeDecalLayer[] DecalLayers { get; }
}
