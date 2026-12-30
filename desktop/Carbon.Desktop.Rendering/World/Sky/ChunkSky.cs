// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Rendering.World.Sky.Islands;
using Carbon.Desktop.Rendering.World.Sky.Motes;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// What the sky keeps of one chunk: what every tile is, where the island's edge runs, and the shapes that hang from it.
/// It is found once and read every frame; a slot of <see cref="SkyAtlas"/> is reused for another chunk.
/// </summary>
internal sealed class ChunkSky
{
    /// <summary>Gets or sets the chunk this holds.</summary>
    public long Key { get; set; }

    /// <summary>Gets or sets whether it holds one.</summary>
    public bool Live { get; set; }

    /// <summary>Gets one byte a tile: the biome in the low six bits and the <see cref="RimShape"/> above them.</summary>
    public byte[] Tiles { get; } = new byte[Chunk2D.Size * Chunk2D.Size];

    public List<RimTile> Rim { get; } = [];

    /// <summary>Gets or sets the art pixel the shapes below were made for; zero before they are made.</summary>
    public float BakedUnit { get; set; }

    public List<CellRun> Rock { get; } = [];

    public List<Hanging> Hangings { get; } = [];

    public List<FallColumn> FallColumns { get; } = [];

    public List<Fall> Falls { get; } = [];
}
