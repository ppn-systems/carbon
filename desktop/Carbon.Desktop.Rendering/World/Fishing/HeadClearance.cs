// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>
/// A cast up the screen would end on the angler, who stands between the eye and the water behind them: a float that
/// would lie on the head is drawn above it, with its rings and the shadow under it, and the line is led past the head.
/// </summary>
internal static class HeadClearance
{
    /// <summary>How far above the point a fisher is drawn from their head, and what they wear on it, reach at most.</summary>
    public const float HeadTop = 38f;

    /// <summary>Half the width of that head.</summary>
    public const float HalfWidth = 14f;

    // The float rides this far above the head: more than six art pixels, and nothing round it reaches down to the hair.
    private const float Gap = 13f;

    // Where the line is drawn out to beside the head, from its middle.
    private const float LinePast = 26f;
    private const float BendAt = 0.55f;

    /// <summary>Gets whether a float at <paramref name="water"/> would lie on the head of the fisher.</summary>
    public static bool Covers(Vector2 water, Vector2 fisher) =>
        water.Y < fisher.Y && water.Y > fisher.Y - HeadTop - Gap && MathF.Abs(water.X - fisher.X) < HalfWidth;

    /// <summary>Gets the cast as it is drawn: the same one, its water moved clear of the head where it has to be.</summary>
    public static CastScene Of(in CastScene scene, Vector2 fisher) => Covers(scene.Water, fisher)
        ? scene with { Water = new Vector2(scene.Water.X, fisher.Y - HeadTop - Gap) }
        : scene;

    /// <summary>
    /// Gets the line to a float that was moved: it does not hang across the head but swings out beside it, on the side
    /// the rod is.
    /// </summary>
    public static LinePose Past(in LinePose line, Vector2 tip, Vector2 fisher)
    {
        Vector2 straight = Vector2.Lerp(tip, line.End, BendAt);
        float side = tip.X < fisher.X ? -1f : 1f;
        float beside = fisher.X + (side * LinePast);
        float aside = side > 0f ? MathF.Max(straight.X, beside) : MathF.Min(straight.X, beside);
        float up = MathF.Min(straight.Y, line.End.Y + LinePast);
        return line with { Sag = 0f, Bow = new Vector2(aside, up) - straight };
    }
}
