// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Baking;

/// <summary>What one bake of a chunk made: its static mesh, and where the overlay animates on it.</summary>
/// <param name="Mesh">The mesh on the graphics card.</param>
/// <param name="Waterfalls">The lips of its waterfalls.</param>
/// <param name="ShoreSpots">The stretches of coast its foam breaks on.</param>
/// <param name="HoldsWidePiece">Whether a piece on it may reach farther than <see cref="ChunkRange.UsualOverhangTiles"/>.</param>
internal readonly record struct BakedChunk(
    ChunkMesh2D Mesh, ChunkTerrainRenderer.WaterfallEdge[] Waterfalls, ChunkTerrainRenderer.ShoreSpot[] ShoreSpots, bool HoldsWidePiece);
