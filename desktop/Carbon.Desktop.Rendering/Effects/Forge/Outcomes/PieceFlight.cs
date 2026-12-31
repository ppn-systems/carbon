// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>
/// Where a broken piece is: thrown out and up, it falls on the anvil's face or past it to the floor, and stays there.
/// A pure function of the time.
/// </summary>
internal static class PieceFlight
{
    private const float Gravity = 170f;
    private const int FaceLeft = SmithAnchors.CentreColumn - 13;
    private const int FaceRight = SmithAnchors.CentreColumn + 20;
    private const int HearthRight = 23;

    /// <summary>Gets the cells a piece has moved from its place in the whole item.</summary>
    /// <param name="index">Which piece.</param>
    /// <param name="piece">Its box in the picture.</param>
    /// <param name="at">Where the whole item stood.</param>
    /// <param name="columns">Columns of the stage.</param>
    /// <param name="age">Seconds since it broke.</param>
    public static (int X, int Y) Offset(int index, in ItemPieces.Piece piece, in SmithAnchors at, int columns, float age)
    {
        float middle = at.ItemColumn + ((piece.Left + piece.Right) * 0.5f);
        int top = at.ItemRow + piece.Top;
        int bottom = at.ItemRow + piece.Bottom;
        float vx = ((middle - SmithAnchors.CentreColumn) * 1.6f) + ((SmithMath.Hash(index + 210) - 0.5f) * 20f);
        float vy = -(30f + (36f * SmithMath.Hash(index + 230)));

        // Over the face it lands on the anvil, else on the floor.
        float onFace = LandingTime(SmithAnchors.AnvilTop + 1 - bottom, vy);
        float there = middle + (vx * onFace);
        bool face = there is >= FaceLeft and <= FaceRight;
        float land = face ? onFace : LandingTime(SmithAnchors.Floor + 1 - (index % 3) - bottom, vy);
        float t = MathF.Min(age, land);

        int x = (int)MathF.Round(vx * t);
        int y = (int)MathF.Round((vy * t) + (0.5f * Gravity * t * t));
        // Not into the fire on the left, nor past the stage.
        x = Math.Clamp(x, HearthRight - (at.ItemColumn + piece.Left), columns - 1 - (at.ItemColumn + piece.Right));
        return (x, Math.Max(y, 1 - top));
    }

    // The later of the two times a throw at vy is drop cells lower; a piece already there lands at once.
    private static float LandingTime(float drop, float vy) =>
        (-vy + MathF.Sqrt(MathF.Max(0f, (vy * vy) + (2f * Gravity * drop)))) / Gravity;
}
