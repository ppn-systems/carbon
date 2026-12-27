// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>A place on a flat roof and which of the things a household keeps up there lies on it.</summary>
internal readonly record struct DeckSpot(float X, float Y, int Kind);

/// <summary>
/// Where the things of a flat roof lie: one cluster for every <see cref="TilesEach"/> tiles of the roof, at most
/// <see cref="Most"/>, each of another kind and in another quarter of the deck, with bare clay between.
/// </summary>
internal static class DeckThings
{
    /// <summary>The most clusters a deck carries.</summary>
    internal const int Most = 3;

    /// <summary>The tiles of a roof one cluster takes.</summary>
    internal const int TilesEach = 20;

    /// <summary>UI: the size of the box a cluster lies in, in world pixels.</summary>
    internal const float Width = 14f * ArtPixels.Size;

    /// <summary>UI: the height of that box.</summary>
    internal const float Height = 10f * ArtPixels.Size;

    private const int Kinds = 4;

    // Bare clay between two clusters.
    private const float Gap = 4f * ArtPixels.Size;

    /// <summary>
    /// Fills <paramref name="spots"/> with the places on <paramref name="deck"/> and returns how many. The roof is the
    /// whole deck when <paramref name="runs"/> is empty, else the tiles of its runs, and a cluster keeps
    /// <paramref name="rim"/> clear of where they end. No cluster lies under <paramref name="covered"/>, and a deck too
    /// small for one stays bare.
    /// </summary>
    public static int Place(
        RectangleF deck,
        int tiles,
        bool one,
        RectangleF covered,
        ReadOnlySpan<RoofRun> runs,
        float tileSize,
        float rim,
        Span<DeckSpot> spots)
    {
        int wanted = one ? 1 : Math.Clamp(tiles / TilesEach, 1, Most);
        uint hash = RoofHash.Of(deck.X, deck.Y);
        float halfW = deck.Width * 0.5f;
        float halfH = deck.Height * 0.5f;
        int count = 0;
        for (int i = 0; i < 4 && count < wanted; i++)
        {
            // Opposite quarters first, so two clusters stand apart.
            int quarter = (int)(((hash >> 4) + (uint)(i < 2 ? i * 3 : i - 1)) % 4u);
            RectangleF part = new(deck.X + ((quarter & 1) * halfW), deck.Y + ((quarter >> 1) * halfH), halfW, halfH);
            if (TryPlace(part, deck, hash >> (8 + i), covered, runs, tileSize, rim, spots[..count], out float x, out float y))
            {
                spots[count] = new DeckSpot(x, y, (int)((hash + (uint)count) % Kinds));
                count++;
            }
        }

        // A deck whose quarters are all too narrow still has room for one somewhere.
        if (count == 0 && TryPlace(deck, deck, hash >> 8, covered, runs, tileSize, rim, spots[..0], out float ax, out float ay))
        {
            spots[count++] = new DeckSpot(ax, ay, (int)(hash % Kinds));
        }

        return count;
    }

    // Tries a few places of a part of the deck, the one the hash names first.
    private static bool TryPlace(
        RectangleF part,
        RectangleF deck,
        uint hash,
        RectangleF covered,
        ReadOnlySpan<RoofRun> runs,
        float tileSize,
        float rim,
        ReadOnlySpan<DeckSpot> taken,
        out float x,
        out float y)
    {
        float roomX = part.Width - Width - (2f * ArtPixels.Size);
        float roomY = part.Height - Height - (2f * ArtPixels.Size);
        for (int i = 0; i < 9; i++)
        {
            float alongX = i == 0 ? hash % 8u / 8f : (i - 1) % 3 * 0.5f;
            float alongY = i == 0 ? (hash >> 3) % 4u / 4f : (i - 1) / 3 * 0.5f;
            x = part.X + ArtPixels.Size + (alongX * MathF.Max(0f, roomX));
            y = part.Y + ArtPixels.Size + (alongY * MathF.Max(0f, roomY));
            if (x + Width <= deck.X + deck.Width && y + Height <= deck.Y + deck.Height
                && Apart(x, y, taken) && !Under(x, y, covered) && Stands(new RectangleF(x, y, Width, Height), runs, tileSize, rim))
            {
                return true;
            }
        }

        (x, y) = (0f, 0f);
        return false;
    }

    private static bool Under(float x, float y, RectangleF covered) =>
        covered.Width > 0f && x < covered.X + covered.Width && covered.X < x + Width && y < covered.Y + covered.Height && covered.Y < y + Height;

    private static bool Apart(float x, float y, ReadOnlySpan<DeckSpot> taken)
    {
        foreach (DeckSpot spot in taken)
        {
            if (MathF.Abs(spot.X - x) < Width + Gap && MathF.Abs(spot.Y - y) < Height + Gap)
            {
                return false;
            }
        }

        return true;
    }

    // Whether every tile under the cluster and its rim carries the deck; a row over a front is all parapet.
    private static bool Stands(RectangleF box, ReadOnlySpan<RoofRun> runs, float tileSize, float rim)
    {
        if (runs.IsEmpty)
        {
            return true;
        }

        const float Drop = RoofGeometry.Lift - 1f;
        int x1 = (int)MathF.Floor((box.X + box.Width + rim) / tileSize);
        int y1 = (int)MathF.Floor((box.Y + box.Height + rim + Drop) / tileSize);
        for (int row = (int)MathF.Floor((box.Y - rim + Drop) / tileSize); row <= y1; row++)
        {
            for (int column = (int)MathF.Floor((box.X - rim) / tileSize); column <= x1; column++)
            {
                if (!Carries(runs, column, row))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool Carries(ReadOnlySpan<RoofRun> runs, int column, int row)
    {
        foreach (ref readonly RoofRun run in runs)
        {
            if (!run.Front && column >= run.X0 && column < run.X1 && row >= run.Row && row < run.Row + run.Rows)
            {
                return true;
            }
        }

        return false;
    }
}
