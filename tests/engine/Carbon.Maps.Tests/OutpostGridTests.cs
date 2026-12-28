// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class OutpostGridTests
{
    [Fact]
    public void Finish_ClosedPlanWithItsFireOnTheWayIn_StillEndsWithAFireAndAChest()
    {
        OutpostGrid grid = new();
        grid.TryPut(0, 3, 'c').Should().BeTrue();
        for (int y = -OutpostLayouts.Reach; y <= OutpostLayouts.Reach; y++)
        {
            for (int x = -OutpostLayouts.Reach; x <= OutpostLayouts.Reach; x++)
            {
                if (Math.Max(Math.Abs(x), Math.Abs(y)) == 6)
                {
                    _ = grid.TryPut(x, y, 'S');
                }
            }
        }

        DeterministicRandom random = new(1UL);
        grid.Finish(ref random);

        string drawn = string.Concat(grid.Rows());
        drawn.Count(sign => sign == 'c').Should().Be(1);
        drawn.Count(sign => sign == 'H').Should().Be(1);
    }
}
