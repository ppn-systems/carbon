// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>The ranks of a skill as a row of square pips, the reached ones in its colour.</summary>
internal static class SkillPips
{
    private static readonly ColorRgba s_empty = new(255, 255, 255, 34);

    public static void Draw(
        GeometryBatch batch, float left, float top, float size, float gap, byte rank, byte max, ColorRgba accent, float swell = 1f)
    {
        for (int i = 0; i < max; i++)
        {
            RectangleF pip = new(left + (i * (size + gap)), top, size, size);
            if (i == rank - 1 && swell > 1f)
            {
                float grow = MathF.Round(size * (swell - 1f) * 0.5f);
                pip = new RectangleF(pip.X - grow, pip.Y - grow, size + (grow * 2f), size + (grow * 2f));
            }

            batch.FillRectangle(in pip, i < rank ? accent : s_empty);
        }
    }

    /// <summary>Gets the width of a row of <paramref name="count"/> pips.</summary>
    public static float Width(int count, float size, float gap) => (count * (size + gap)) - gap;
}
