// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.VectorArt.Biomes;

/// <summary>The micro-details a biome stamps on its tiles, and how often.</summary>
public sealed class BiomeTileDetails
{
    /// <summary>Initializes the details; the chance is held within a percentage.</summary>
    public BiomeTileDetails(int chancePercent, CompiledVectorShape[][] variants)
    {
        this.ChancePercent = Math.Clamp(chancePercent, 0, 100);
        this.Variants = variants;
    }

    /// <summary>Percentage chance per tile to stamp a surface micro-detail decal.</summary>
    public int ChancePercent { get; }

    /// <summary>Array of pre-compiled tile micro-detail decal variants in <c>[0..32]</c> tile space.</summary>
    public CompiledVectorShape[][] Variants { get; }
}
