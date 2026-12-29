// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.VectorArt;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Where the things of a house hang on the front of a room: two kinds taking turns, one for every
/// <see cref="TilesEach"/> free wall tiles or part of them, at most <see cref="Most"/>, spread along the wall and never
/// over a door, a window or the sign. The kinds are the first two, in the order the household likes them, that the wall
/// has room for.
/// </summary>
internal static class WallThingLayout
{
    /// <summary>The most things a room shows.</summary>
    internal const int Most = 3;

    /// <summary>The free wall tiles one thing takes.</summary>
    internal const int TilesEach = 4;

    // What a door, a window and a sign take of the wall on each side of their middle, and the wall's own two ends.
    private const float DoorHalf = 12f;
    private const float WindowHalf = 10f;
    private const float SignHalf = 13f;
    private const float End = 3f;
    private const int Kinds = 2;
    private const float Apart = 3f;
    private const int MostBlocked = 24;

    /// <summary>
    /// Adds the things of one room to <paramref name="into"/> and takes their quads from <paramref name="spare"/>. A
    /// thing that fits nowhere, or that the house can no longer afford, is left out.
    /// </summary>
    public static void Place(
        in FrontWall wall,
        ReadOnlySpan<CompiledHouseArt> kinds,
        ref int spare,
        List<WallThing> into)
    {
        if (kinds.IsEmpty)
        {
            return;
        }

        float length = 0f;
        int free = 0;
        foreach (HouseFrontLayout.Span span in wall.Spans)
        {
            length += (span.X1 - span.X0) * wall.TileSize;
            for (int column = span.X0; column < span.X1; column++)
            {
                if (!HouseFrontLayout.TryGetDoor(wall.Grid, column, span.Row, out _) && (column, span.Row) != wall.Sign)
                {
                    free++;
                }
            }
        }

        int wanted = Math.Min(Most, (free + TilesEach - 1) / TilesEach);
        int first = into.Count;
        if (wall.OneOfEach)
        {
            wanted = Math.Min(wanted, kinds.Length);
            for (int i = 0; i < wanted; i++)
            {
                if (kinds[i].Shapes.Length <= spare && TryFind(in wall, kinds[i].Width, (i + 0.5f) * length / wanted, into, first, out float x, out int row))
                {
                    into.Add(new WallThing(kinds[i], x, row));
                    spare -= kinds[i].Shapes.Length;
                }
            }

            return;
        }

        Span<int> kept = stackalloc int[Kinds];
        int keeps = 0;
        for (int i = 0; i < wanted; i++)
        {
            // Where along the whole front the thing would best be.
            float along = (i + 0.5f) * length / wanted;

            // While the house has not its two kinds, a new one comes first; then the two take turns.
            for (int turn = 0; turn < (keeps == Kinds ? Kinds : kinds.Length + keeps); turn++)
            {
                int kind =
                    keeps == Kinds ? kept[(i + turn) % Kinds] :
                    turn < kinds.Length ? turn :
                    kept[turn - kinds.Length];
                CompiledHouseArt art = kinds[kind];
                if ((keeps < Kinds && turn < kinds.Length && kept[..keeps].Contains(kind))
                    || art.Shapes.Length > spare
                    || !TryFind(in wall, art.Width, along, into, first, out float x, out int row))
                {
                    continue;
                }

                into.Add(new WallThing(art, x, row));
                spare -= art.Shapes.Length;
                if (keeps < Kinds && !kept[..keeps].Contains(kind))
                {
                    kept[keeps++] = kind;
                }

                break;
            }
        }
    }

    // The free place of this width nearest to a distance along the front.
    private static bool TryFind(
        in FrontWall wall,
        float width,
        float along,
        List<WallThing> taken,
        int first,
        out float x,
        out int row)
    {
        float best = float.MaxValue;
        (x, row) = (0f, 0);
        float before = 0f;
        Span<(float From, float To)> blocked = stackalloc (float, float)[MostBlocked];
        float tileSize = wall.TileSize;
        foreach (HouseFrontLayout.Span span in wall.Spans)
        {
            float from = (span.X0 * tileSize) + End;
            float to = (span.X1 * tileSize) - End;
            int count = Blocked(in wall, span, taken, first, blocked);
            float wanted = (span.X0 * tileSize) + along - before - (width * 0.5f);
            before += (span.X1 - span.X0) * tileSize;

            // The wanted place, or against either side of what is in the way.
            for (int i = -1; i < count * 2; i++)
            {
                float at = MathF.Floor(i < 0 ? wanted : (i & 1) == 0 ? blocked[i / 2].To : blocked[i / 2].From - width);
                at = Math.Clamp(at, from, MathF.Max(from, to - width));
                float off = MathF.Abs(at - wanted);
                if (off < best && at + width <= to && Clear(blocked[..count], at, at + width))
                {
                    (best, x, row) = (off, at, span.Row);
                }
            }
        }

        return best < float.MaxValue;
    }

    private static int Blocked(
        in FrontWall wall,
        HouseFrontLayout.Span span,
        List<WallThing> taken,
        int first,
        Span<(float From, float To)> into)
    {
        int count = 0;
        for (int column = span.X0; column < span.X1 && count < into.Length; column++)
        {
            float middle = (column + 0.5f) * wall.TileSize;
            if (HouseFrontLayout.TryGetDoor(wall.Grid, column, span.Row, out _))
            {
                into[count++] = (middle - DoorHalf, middle + DoorHalf);
            }
            else if ((column, span.Row) == wall.Sign)
            {
                into[count++] = (middle - SignHalf, middle + SignHalf);
            }
        }

        foreach (HouseFrontLayout.Window window in wall.Windows)
        {
            if ((int)MathF.Floor(window.Y / wall.TileSize) == span.Row && count < into.Length)
            {
                into[count++] = (window.X - WindowHalf, window.X + WindowHalf);
            }
        }

        for (int i = first; i < taken.Count && count < into.Length; i++)
        {
            if (taken[i].Row == span.Row)
            {
                into[count++] = (taken[i].X - Apart, taken[i].X + taken[i].Art.Width + Apart);
            }
        }

        return count;
    }

    private static bool Clear(ReadOnlySpan<(float From, float To)> blocked, float from, float to)
    {
        foreach ((float a, float b) in blocked)
        {
            if (from < b && a < to)
            {
                return false;
            }
        }

        return true;
    }
}
