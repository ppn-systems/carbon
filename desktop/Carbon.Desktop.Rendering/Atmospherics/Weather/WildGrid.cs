// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics.Weather;

/// <summary>A fixed grid over the world whose cells hold the same hashed place every time they are asked.</summary>
internal static class WildGrid
{
    /// <summary>Gets the seed of a cell; <paramref name="salt"/> keeps one kind of thing apart from another.</summary>
    public static uint Seed(int cellX, int cellY, uint salt)
    {
        uint h = ((uint)cellX * 0x9E3779B1u) ^ ((uint)cellY * 0x85EBCA77u) ^ (salt * 0xC2B2AE3Du);
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        return h ^ (h >> 12);
    }

    /// <summary>Gets the seed of a place in the world (a prop's position).</summary>
    public static uint Seed(Vector2 position, uint salt) =>
        Seed((int)MathF.Round(position.X), (int)MathF.Round(position.Y), salt);

    /// <summary>Gets the cell's own point: anywhere in its middle four fifths.</summary>
    public static Vector2 Point(int cellX, int cellY, float cell, uint seed) =>
        new(
            (cellX + 0.1f + (0.8f * AmbientAnimator.Hash01(seed, 1))) * cell,
            (cellY + 0.1f + (0.8f * AmbientAnimator.Hash01(seed, 2))) * cell);

    /// <summary>Gets the biome under a world position.</summary>
    public static BiomeKind BiomeAt(ChunkWorld2D world, float tileSize, Vector2 position) =>
        world.Ground.PeekTile((int)MathF.Floor(position.X / tileSize), (int)MathF.Floor(position.Y / tileSize)).Biome;
}
