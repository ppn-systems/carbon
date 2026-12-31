// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>
/// A cast up the screen would end on the angler, who stands between the eye and the water behind them: a float that
/// would lie on the head is drawn above it, with its rings and the shadow under it, and the line is led past the head.
/// </summary>
internal static class HeadClearance
{
    // The float rides this far above the head: more than six art pixels, and nothing round it reaches down to the hair.
    private const float Gap = 13f;

    // Where the line is drawn out to beside the head, from its middle.
    private const float LinePast = 26f;
    private const float BendAt = 0.55f;

    // How far above a float across the head from the rod the line is drawn, so that it goes over the head to reach it.
    private const float LineOver = 9f;

    // Beside the head only what lies this far up is high enough for its ring to reach the chin.
    private const float SideRise = FisherFigure.Chin - FishingWaterPainter.RingRise;

    /// <summary>
    /// Gets whether what a float at <paramref name="water"/> draws would lie on the head of the fisher: the float itself
    /// over the head, or the rings, drops and shadow round one beside it.
    /// </summary>
    public static bool Covers(Vector2 water, Vector2 fisher)
    {
        float aside = MathF.Abs(water.X - fisher.X);
        if (water.Y >= fisher.Y || water.Y <= fisher.Y - FisherFigure.HeadTop - Gap)
        {
            return false;
        }

        return aside < FisherFigure.HalfWidth ||
            (aside < FisherFigure.HalfWidth + FishingWaterPainter.WidestAside && water.Y < fisher.Y - SideRise);
    }

    /// <summary>Gets the cast as it is drawn: the same one, its water moved clear of the head where it has to be.</summary>
    public static CastScene Of(in CastScene scene, Vector2 fisher) => Covers(scene.Water, fisher)
        ? scene with { Water = new Vector2(scene.Water.X, fisher.Y - FisherFigure.HeadTop - Gap) }
        : scene;

    /// <summary>
    /// Gets the line to a float that was moved: it does not hang across the head but swings out beside it, on the side
    /// the rod is, and over it to a float on the other side.
    /// </summary>
    public static LinePose Past(in LinePose line, Vector2 tip, Vector2 fisher)
    {
        Vector2 straight = Vector2.Lerp(tip, line.End, BendAt);
        float side = tip.X < fisher.X ? -1f : 1f;
        float beside = fisher.X + (side * LinePast);
        float aside = side > 0f ? MathF.Max(straight.X, beside) : MathF.Min(straight.X, beside);
        bool across = (line.End.X - fisher.X) * side < 0f;
        float up = across ? line.End.Y - LineOver : MathF.Min(straight.Y, line.End.Y + LinePast);
        return line with { Sag = 0f, Bow = new Vector2(aside, up) - straight };
    }
}
