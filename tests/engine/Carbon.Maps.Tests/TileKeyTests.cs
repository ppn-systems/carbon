// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class TileKeyTests
{
    // Commands and saved sets carry the number, so it is pinned: X in the high half, Y in the low half.
    [Theory]
    [InlineData(0, 0, 0L)]
    [InlineData(1, 2, 0x0000_0001_0000_0002L)]
    [InlineData(-1, 1, unchecked((long)0xFFFF_FFFF_0000_0001UL))]
    [InlineData(1, -1, 0x0000_0001_FFFF_FFFFL)]
    [InlineData(int.MinValue, int.MaxValue, unchecked((long)0x8000_0000_7FFF_FFFFUL))]
    public void Pack_ATile_KeepsTheNumberAndGivesTheTileBack(int x, int y, long key)
    {
        TileKey.Pack(x, y).Should().Be(key);

        TileKey.Unpack(key).Should().Be((x, y));
    }
}
