// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 384: a cloud has no straight slab under it, and a low one reads by two soft tones.</summary>
public sealed class CloudShapeTests
{
    private const int LongestLevel = 20;

    private static readonly ColorRgba s_lit = new(250, 250, 250);
    private static readonly ColorRgba s_body = new(200, 200, 200);
    private static readonly ColorRgba s_under = new(100, 100, 100);

    [Theory]
    [InlineData(7, false)]
    [InlineData(9, true)]
    [InlineData(13, false)]
    [InlineData(16, true)]
    public void The_underside_of_a_cloud_is_never_level_for_more_than_twenty_cells(int size, bool turned)
    {
        RecordedCells cells = new();

        CloudCluster.Paint(cells, 0, 0, size, turned, s_lit, s_body, s_under);

        int[] foot = Undersides(cells);
        int longest = 0;
        int level = 0;
        for (int i = 0; i < foot.Length; i++)
        {
            level = i > 0 && foot[i] == foot[i - 1] ? level + 1 : 1;
            longest = System.Math.Max(longest, level);
        }

        longest.Should().BeLessThanOrEqualTo(LongestLevel);
        foot[0].Should().BeLessThan(foot.Max(), "the base is drawn in at its ends");
        foot[^1].Should().BeLessThan(foot.Max(), "the base is drawn in at its ends");
    }

    [Theory]
    [InlineData(8)]
    [InlineData(14)]
    public void A_cloud_leaves_no_hole_between_its_tones(int size)
    {
        RecordedCells cells = new();

        CloudCluster.Paint(cells, 0, 0, size, turned: false, s_lit, s_body, s_under);

        foreach (IGrouping<int, int> column in cells.Cells.Keys.GroupBy(cell => cell.X, cell => cell.Y))
        {
            column.Should().HaveCount(column.Max() - column.Min() + 1, $"column {column.Key} is solid from its top to its foot");
        }
    }

    [Theory]
    [InlineData(8)]
    [InlineData(14)]
    public void A_low_cloud_keeps_the_shade_to_one_cell_of_its_base(int size)
    {
        RecordedCells cells = new();
        ColorRgba cap = new(230, 230, 230);
        ColorRgba belly = new(150, 150, 150);

        CloudCluster.PaintDeep(cells, 0, 0, size, turned: false, cap, belly, s_under);

        cells.Cells.Values.Should().Contain(cap).And.Contain(belly).And.Contain(s_under);
        cells.Cells.GroupBy(cell => cell.Key.X).Should().OnlyContain(column => column.Count(cell => cell.Value == s_under) <= 1);
    }

    // The lowest painted row of every column, left to right.
    private static int[] Undersides(RecordedCells cells)
    {
        SortedDictionary<int, int> foot = [];
        foreach ((int x, int y) in cells.Cells.Keys)
        {
            foot[x] = foot.TryGetValue(x, out int lowest) ? System.Math.Max(lowest, y) : y;
        }

        return [.. foot.Values];
    }
}
