// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// The pair of foam clusters a mark of the wake carries: they open 14 degrees to each side of the way the boat went, from
/// the beam, and grow smaller and thinner with age, leaving the middle calm. A pure function of the mark and the time.
/// </summary>
/// <param name="Port">The cluster on one side, in world units.</param>
/// <param name="Starboard">The one on the other.</param>
/// <param name="Cells">How many cells a cluster has, 2 to 5.</param>
/// <param name="Alpha">Their opacity, 0 to 1.</param>
internal readonly record struct WakeFoam(Vector2 Port, Vector2 Starboard, int Cells, float Alpha)
{
    public const float OpeningDegrees = 14f;
    public const int MostCells = 5;
    public const int FewestCells = 2;

    /// <summary>World units of the way between two pairs.</summary>
    public const float Every = 7f;

    // The ground is seen at a tilt: depth on screen is foreshortened.
    private const float Depth = 0.65f;

    private static readonly float s_opening = MathF.Tan(OpeningDegrees * MathF.PI / 180f);

    /// <summary>Resolves the foam of a mark that now lies <paramref name="behind"/> world units behind the stern.</summary>
    public static WakeFoam Of(in WakeMark mark, float behind, float time, bool still)
    {
        float age = Math.Clamp((time - mark.Born) / BoatWake.Seconds, 0f, 1f);
        float aside = (mark.Beam * 0.5f) + (behind * s_opening);
        Vector2 side = new(-mark.Heading.Y * aside, mark.Heading.X * aside * Depth);
        int cells = still ? FewestCells + 1 : MostCells - (int)(age * (MostCells - FewestCells + 0.999f));
        return new WakeFoam(mark.Position + side, mark.Position - side, Math.Max(FewestCells, cells), 1f - (age * age));
    }
}
