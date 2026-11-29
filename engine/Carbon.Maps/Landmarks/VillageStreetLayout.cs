// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// Generates and prunes the radiating boulevards and side lanes of a village layout.
/// </summary>
internal static class VillageStreetLayout
{
    public const float MainStreetWidth = 2.2f;
    private const float LaneWidth = 1.6f;
    private const float ArmStartOffset = 4.6f;
    private const float StreetTail = 1f;
    private const float JunctionTolerance = 0.05f;

    // The main street (two or three arms radiating from outside the plaza) and three or four side lanes.
    public static List<LandmarkPath> LayStreets(VillageDraft c, VillageSiteTerrain terrain)
    {
        float heading = c.Hash01(700) * MathF.Tau;
        List<float> headings = [heading, heading + MathF.PI + ((c.Hash01(701) - 0.5f) * 0.7f)];
        if (c.Hash(702) % 2 == 0)
        {
            headings.Add(heading + (MathF.PI * 0.5f) + ((c.Hash01(703) - 0.5f) * 0.8f));
        }

        List<LandmarkPath> streets = [];
        List<(int First, int Count, float Length, float Angle, float Bend)> arms = [];
        float reach = c.Radius - ArmStartOffset - 1.5f;
        for (int i = 0; i < Math.Min(headings.Count, 3); i++)
        {
            float bend = (c.Hash01(710 + i) - 0.5f) * 0.6f;
            float sx = c.CenterX + (LandmarkPlanContext.Cos(headings[i]) * ArmStartOffset);
            float sy = c.CenterY + (LandmarkPlanContext.Sin(headings[i]) * ArmStartOffset);
            int first = streets.Count;
            float length = AddArm(c, terrain, streets, sx, sy, headings[i], bend, reach, MainStreetWidth);
            if (length > 0f)
            {
                arms.Add((first, streets.Count - first, length, headings[i], bend));
            }
        }

        int lanes = arms.Count == 0 ? 0 : 3 + (int)(c.Hash(720) % 2);
        for (int i = 0; i < lanes; i++)
        {
            (int first, int count, float length, float armAngle, float armBend) = arms[(int)(c.Hash(721 + i) % (uint)arms.Count)];
            float at = length * (0.40f + (c.Hash01(725 + i) * 0.45f));
            (float sx, float sy, int segment) = PointAlong(streets, first, count, at);
            float angle = armAngle + (segment * armBend);
            float side = (c.Hash(730 + i) & 1) == 0 ? 1f : -1f;
            float laneAngle = angle + (side * ((MathF.PI / 2f) + ((c.Hash01(735 + i) - 0.5f) * 0.6f)));
            float laneLength = 10f + (c.Hash01(740 + i) * 8f);
            _ = AddArm(c, terrain, streets, sx, sy, laneAngle, (c.Hash01(745 + i) - 0.5f) * 0.5f, laneLength, LaneWidth);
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

    // The point at a distance along an arm's segments, and which of its segments (0 or 1) it lies on.
    private static (float X, float Y, int Segment) PointAlong(List<LandmarkPath> streets, int first, int count, float distance)
    {
        for (int i = first; i < first + count; i++)
        {
            LandmarkPath s = streets[i];
            float dx = s.X1 - s.X0;
            float dy = s.Y1 - s.Y0;
            float length = MathF.Sqrt((dx * dx) + (dy * dy));
            if (distance <= length || i == first + count - 1)
            {
                float t = length <= 1e-6f ? 0f : Math.Clamp(distance / length, 0f, 1f);
                return (s.X0 + (dx * t), s.Y0 + (dy * t), i - first);
            }

            distance -= length;
        }

        return (streets[first].X0, streets[first].Y0, 0);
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

    // Adds a street arm of two bent segments that stops where the ground stops being buildable. Returns its length.
    private static float AddArm(VillageDraft c, VillageSiteTerrain terrain, List<LandmarkPath> streets, float x, float y, float angle, float bend, float maxLength, float width)
    {
        float half = maxLength * 0.5f;
        float total = 0f;
        for (int segment = 0; segment < 2; segment++)
        {
            float a = angle + (segment * bend);
            float dx = LandmarkPlanContext.Cos(a);
            float dy = LandmarkPlanContext.Sin(a);
            int prevTx = (int)MathF.Floor(x);
            int prevTy = (int)MathF.Floor(y);
            if (!terrain.IsBuildable(prevTx, prevTy))
            {
                break;
            }

            float length = 0f;
            while (length < half)
            {
                float nx = x + (dx * (length + 0.5f));
                float ny = y + (dy * (length + 0.5f));
                int tx = (int)MathF.Floor(nx);
                int ty = (int)MathF.Floor(ny);
                if (!terrain.IsBuildable(tx, ty) || !c.WithinRadius(nx, ny, c.Radius - 1f))
                {
                    break;
                }

                if (tx != prevTx && ty != prevTy && !terrain.IsBuildable(tx, prevTy) && !terrain.IsBuildable(prevTx, ty))
                {
                    break;
                }

                prevTx = tx;
                prevTy = ty;
                length += 0.5f;
            }

            if (length < 1f)
            {
                break;
            }

            float ex = x + (dx * length);
            float ey = y + (dy * length);
            streets.Add(new LandmarkPath(x, y, ex, ey, width));
            total += length;
            x = ex;
            y = ey;
            if (length < half)
            {
                break;
            }
        }

        return total;
    }
}
