// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Landmarks.Villages;

/// <summary>
/// Generates and prunes orthogonal Minecraft-style avenues and side lanes of a village layout.
/// </summary>
internal static class VillageStreetLayout
{
    public const float MainStreetWidth = 3.0f;
    private const float LaneWidth = 2.0f;
    private const int ArmStartTileOffset = 4;
    private const int MinArmLength = 4;
    private const float StreetTail = 1.0f;
    private const float JunctionTolerance = 0.05f;

    public static (int Min, int Max) CrossTileBounds(float center, float width)
    {
        if (width >= 2.5f)
        {
            int c = (int)MathF.Floor(center);
            return (c - 1, c + 1);
        }

        if (width >= 1.5f)
        {
            int min = (int)MathF.Floor(center - 0.5f);
            return (min, min + 1);
        }

        int single = (int)MathF.Floor(center);
        return (single, single);
    }

    // Orthogonal 3-wide main/cross avenues radiating from outside the 7x7 plaza square, plus 2-wide side lanes at 90 degrees.
    public static List<LandmarkPath> LayStreets(VillageDraft c, VillageSiteTerrain terrain)
    {
        int cx = c.Poi.TileX;
        int cy = c.Poi.TileY;
        bool mainHorizontal = (c.Hash(700) & 1) == 0;
        bool mirrorLanes = (c.Hash(701) & 1) == 0;
        int laneOffset = 15 + (int)(c.Hash(702) % 4);

        List<LandmarkPath> streets = [];
        int maxReach = Math.Max(MinArmLength, (int)MathF.Floor(c.Radius) - ArmStartTileOffset - 2);

        (int Dx, int Dy)[] primaryDirs = mainHorizontal ? [(1, 0), (-1, 0)] : [(0, 1), (0, -1)];
        (int Dx, int Dy)[] crossDirs = mainHorizontal ? [(0, 1), (0, -1)] : [(1, 0), (-1, 0)];
        (int Dx, int Dy)[] allDirs = [primaryDirs[0], primaryDirs[1], crossDirs[0], crossDirs[1]];

        int[] armLengths = new int[4];
        for (int i = 0; i < 4; i++)
        {
            (int dx, int dy) = allDirs[i];
            float sx = cx + 0.5f + (dx * ArmStartTileOffset);
            float sy = cy + 0.5f + (dy * ArmStartTileOffset);
            StreetArm arm = new((sx, sy), Heading: (dx, dy), maxReach, MainStreetWidth);
            armLengths[i] = AddCardinalArm(c, terrain, streets, in arm);
        }

        for (int i = 0; i < 4; i++)
        {
            int armLen = armLengths[i];
            if (armLen < MinArmLength + 2)
            {
                continue;
            }

            int distFromCenter = Math.Min(laneOffset, ArmStartTileOffset + armLen - 2);
            if (distFromCenter < 12)
            {
                continue;
            }

            (int adx, int ady) = allDirs[i];
            int ldx = mirrorLanes ? -ady : ady;
            int ldy = mirrorLanes ? adx : -adx;

            float sx;
            float sy;
            if (adx != 0)
            {
                int edgeX = cx + (adx * distFromCenter);
                sx = adx > 0 ? edgeX : edgeX + 1;
                sy = cy + 0.5f;
            }
            else
            {
                int edgeY = cy + (ady * distFromCenter);
                sx = cx + 0.5f;
                sy = ady > 0 ? edgeY : edgeY + 1;
            }

            int maxLane = 14 + (int)(c.Hash(730 + i) % 5);
            StreetArm lane = new((sx, sy), Heading: (ldx, ldy), maxLane, LaneWidth);
            _ = AddCardinalArm(c, terrain, streets, in lane);
        }

        return streets;
    }

    // Drops every street no door path and no kept street joins, and ends each street a tile past its last junction, so no
    // lane runs on to a beach or a river bank with nothing on it. Repeats until stable: dropping a lane can free the end of
    // the arm it branched from.
    public static List<LandmarkPath> PruneStreets(List<LandmarkPath> paths, int streetCount)
    {
        List<LandmarkPath> streets = paths.GetRange(0, streetCount);
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int i = streets.Count - 1; i >= 0; i--)
            {
                LandmarkPath street = streets[i];
                float needed = -1f;
                for (int k = streetCount; k < paths.Count; k++)
                {
                    needed = MathF.Max(needed, JunctionAlong(street, paths[k].X1, paths[k].Y1, atStart: true));
                }

                for (int j = 0; j < streets.Count; j++)
                {
                    if (j != i)
                    {
                        needed = MathF.Max(needed, JunctionAlong(street, streets[j].X0, streets[j].Y0, atStart: false));
                    }
                }

                float dx = street.X1 - street.X0;
                float dy = street.Y1 - street.Y0;
                float length = MathF.Sqrt((dx * dx) + (dy * dy));
                if (needed < 0f)
                {
                    streets.RemoveAt(i);
                    changed = true;
                }
                else if (needed + StreetTail < length - 0.01f)
                {
                    float keep = (needed + StreetTail) / length;
                    streets[i] = street with { X1 = street.X0 + (dx * keep), Y1 = street.Y0 + (dy * keep) };
                    changed = true;
                }
            }
        }

        streets.AddRange(paths.GetRange(streetCount, paths.Count - streetCount));
        return streets;
    }

    // How far along a street a point joins it (tiles from the street's start), or -1 when it does not join it. Another street
    // starting where this one starts (the square, where every main arm begins) is not a junction; a door path there is.
    private static float JunctionAlong(in LandmarkPath street, float x, float y, bool atStart)
    {
        if (street.DistanceSquaredTo(x, y) > JunctionTolerance * JunctionTolerance)
        {
            return -1f;
        }

        float along = MathF.Sqrt(((x - street.X0) * (x - street.X0)) + ((y - street.Y0) * (y - street.Y0)));
        return along < 0.01f && !atStart ? -1f : along;
    }

    // Adds a strictly cardinal street arm stopping cleanly before unbuildable terrain or village perimeter. Returns its tile length.
    private static int AddCardinalArm(VillageDraft c, VillageSiteTerrain terrain, List<LandmarkPath> streets, in StreetArm arm)
    {
        ((float sx, float sy), (int dx, int dy), int maxLength, float width) = arm;
        if (!IsCrossSectionBuildable(c, terrain, sx, sy, dx, width))
        {
            return 0;
        }

        int length = 0;
        while (length < maxLength)
        {
            float nx = sx + (dx * (length + 1));
            float ny = sy + (dy * (length + 1));
            if (!IsCrossSectionBuildable(c, terrain, nx, ny, dx, width))
            {
                break;
            }

            length++;
        }

        if (length < MinArmLength)
        {
            return 0;
        }

        streets.Add(new LandmarkPath(sx, sy, sx + (dx * length), sy + (dy * length), width));
        return length;
    }

    private static bool IsCrossSectionBuildable(VillageDraft c, VillageSiteTerrain terrain, float x, float y, int dx, float width)
    {
        float limit = c.Radius - 1.5f;
        if (dx != 0)
        {
            int tx = (int)MathF.Floor(x);
            (int minY, int maxY) = CrossTileBounds(y, width);
            for (int ty = minY; ty <= maxY; ty++)
            {
                if (!terrain.IsBuildable(tx, ty) || !c.WithinRadius(tx + 0.5f, ty + 0.5f, limit))
                {
                    return false;
                }
            }
        }
        else
        {
            int ty = (int)MathF.Floor(y);
            (int minX, int maxX) = CrossTileBounds(x, width);
            for (int tx = minX; tx <= maxX; tx++)
            {
                if (!terrain.IsBuildable(tx, ty) || !c.WithinRadius(tx + 0.5f, ty + 0.5f, limit))
                {
                    return false;
                }
            }
        }

        return true;
    }

    // An arm still to be laid: where it starts, the cardinal step it takes, how many tiles it may reach and its width.
    private readonly record struct StreetArm((float X, float Y) Start, (int Dx, int Dy) Heading, int MaxLength, float Width);
}
