// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class MaterialCostTests
{
    [Theory]
    [InlineData(4, 0.75f, 3)]
    [InlineData(3, 0.75f, 2)]
    [InlineData(1, 0.75f, 0)]
    [InlineData(5, 1f, 5)]
    [InlineData(5, 0f, 0)]
    public void Refund_Share_IsRoundedDown(int quantity, float share, int expected) =>
        Assert.Equal(expected, new MaterialCost("planks", quantity).Refund(share));
}
