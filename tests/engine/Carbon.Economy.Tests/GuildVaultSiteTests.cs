// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Vault;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

public sealed class GuildVaultSiteTests
{
    [Fact]
    public void Tile_ComesFromTheShippedMap() => GuildVaultSite.Tile.Should().NotBe((0, 0));

    [Theory]
    [InlineData("skyhaven", 0, 0, true)]
    [InlineData("SKYHAVEN", 0, 0, true)]
    [InlineData("frontier", 0, 0, false)]
    [InlineData("skyhaven", 1, 0, false)]
    public void IsChest_IsTheOneTileOfTheOneWorld(string worldId, int offsetX, int offsetY, bool expected) =>
        GuildVaultSite.IsChest(worldId, GuildVaultSite.Tile.X + offsetX, GuildVaultSite.Tile.Y + offsetY).Should().Be(expected);
}
