// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// A plant as it is drawn, one letter a cell (<see cref="CropPalette"/>) and a dot for none, without its outer
/// outline; <c>#</c> marks an outline inside the plant, between parts of one colour. The
/// middle letter of a row stands over the plant's middle and the last row on the ground.
/// </summary>
/// <param name="Hinge">The row that parts the head of the plant from its foot, counted up from the ground as a negative.</param>
/// <param name="Rows">The rows from the top down.</param>
/// <param name="Rise">How many cells the plant grows in the second half of its stage.</param>
internal sealed record CropSketch(int Hinge, string[] Rows, int Rise = 1)
{
    /// <summary>
    /// Gets the plant of the second half: the stem row, the one at the hinge, stands <see cref="Rise"/> times more, so that
    /// the outline is drawn round the longer stem and the head stands higher.
    /// </summary>
    public CropSketch Grown()
    {
        int stem = this.Rows.Length + this.Hinge;
        string[] rows = new string[this.Rows.Length + this.Rise];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = this.Rows[i <= stem ? i : Math.Max(stem, i - this.Rise)];
        }

        return this with { Hinge = this.Hinge - this.Rise, Rows = rows };
    }
}
