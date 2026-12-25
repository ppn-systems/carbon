// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The size of a cloud (prompt 284 D2).</summary>
public sealed class CloudShapesTests
{
    [Fact]
    public void Pick_EveryShape_IsNoWiderThan56Pixels()
    {
        for (uint hash = 0; hash < 64U; hash++)
        {
            int left = int.MaxValue;
            int right = 0;
            foreach (CloudRun run in CloudShapes.Pick(hash))
            {
                left = Math.Min(left, run.Column);
                right = Math.Max(right, run.Column + run.Length);
            }

            ((right - left) * FogClouds.Cell).Should().BeInRange(24f, 56f, $"shape {hash}");
        }
    }
}
