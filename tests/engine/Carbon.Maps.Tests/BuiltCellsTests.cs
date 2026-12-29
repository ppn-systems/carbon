// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A cell where something was built always says so; most others say that nothing was.</summary>
public sealed class BuiltCellsTests
{
    [Fact]
    public void MayHold_ACellNotedAnywhere_IsTrueThereAndNotBesideIt()
    {
        foreach ((int x, int y) in new[] { (0, 0), (-1, -1), (255, 63), (-40_000, 70_001) })
        {
            BuiltCells cells = new();
            cells.MayHold(x, y).Should().BeFalse();

            cells.Note(x, y);

            cells.MayHold(x, y).Should().BeTrue();
            cells.MayHold(x + 1, y).Should().BeFalse();
            cells.MayHold(x, y + 1).Should().BeFalse();
        }
    }

    [Fact]
    public void MayHold_ACell256CellsAway_AnswersPerhaps()
    {
        BuiltCells cells = new();

        cells.Note(5, 9);

        cells.MayHold(5 + 256, 9 - 256).Should().BeTrue("one bit stands for both");
    }
}
