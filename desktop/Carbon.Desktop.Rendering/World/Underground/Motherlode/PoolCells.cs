// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Underground.Motherlode;

/// <summary>The cells of a poison pool, counted from its centre. A pure function of its radius.</summary>
internal static class PoolCells
{
    /// <summary>The side of a cell in world units.</summary>
    public const float Cell = 3f;

    /// <summary>Gets how far a row of cells reaches to either side of the centre, in cells; -1 outside the pool.</summary>
    public static int HalfRow(int row, float radius)
    {
        float y = (row + 0.5f) * Cell;
        float left = (radius * radius) - (y * y);
        return left <= 0f ? -1 : (int)MathF.Round(MathF.Sqrt(left) / Cell);
    }

    /// <summary>
    /// Gets the cell of the broken rim at a step of the way round, by its centre; false where the rim is broken. Its outer
    /// edge lies on the radius.
    /// </summary>
    public static bool TryRim(int step, float radius, out float x, out float y)
    {
        int steps = RimSteps(radius);
        float angle = MathF.Tau * step / steps;
        float inner = radius - (Cell * 0.5f);
        x = MathF.Cos(angle) * inner;
        y = MathF.Sin(angle) * inner;
        return step % 9 is not (3 or 4);
    }

    /// <summary>Gets how many steps go round the rim.</summary>
    public static int RimSteps(float radius) => (int)MathF.Ceiling(MathF.Tau * radius / Cell);
}
