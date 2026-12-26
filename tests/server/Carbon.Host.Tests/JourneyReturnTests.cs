// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Up by any way and down by the balloon: one comes back where one began (ADR-187 D7).</summary>
public sealed class JourneyReturnTests
{
    [Fact]
    public async Task UpByAWaystone_DownByTheBalloon_LandsBesideThatWaystone()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (int X, int Y) stone = worlds.RaiseWaystone(40, 0);
        await worlds.BalloonUpAsync().ConfigureAwait(true);
        await worlds.BalloonDownAsync().ConfigureAwait(true);

        await worlds.WaystoneUpAsync(stone).ConfigureAwait(true);
        await worlds.BalloonDownAsync().ConfigureAwait(true);

        worlds.World.WorldId.Should().Be("overworld");
        worlds.TilesFrom(stone).Should().BeLessThanOrEqualTo(3);
    }

    [Fact]
    public async Task UpByASecondBalloon_DownByTheBalloon_LandsBesideIt()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (int sx, int sy) = worlds.World.Chunks.SpawnTile;
        (int X, int Y) balloon = JourneyWorlds.OpenGround(worlds.World, sx + 40, sy + 20);
        worlds.PlaceOwned(balloon.X, balloon.Y, StructureKind.AirshipBalloon);
        worlds.StandOn(balloon.X - 1, balloon.Y);

        await worlds.InteractAsync("skyhaven", balloon.X, balloon.Y).ConfigureAwait(true);
        await worlds.BalloonDownAsync().ConfigureAwait(true);

        worlds.TilesFrom(balloon).Should().BeLessThanOrEqualTo(3);
    }

    [Fact]
    public async Task AWallBuiltOnThePlaceMeanwhile_PutsThemDownBesideIt()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (int X, int Y) stone = worlds.RaiseWaystone(40, 0);
        AuthoritativeWorld overworld = worlds.World;
        await worlds.WaystoneUpAsync(stone).ConfigureAwait(true);
        overworld.Chunks.Buildings.ForcePlaceStructure(stone.X + 1, stone.Y, StructureKind.StoneWall);
        overworld.Chunks.Buildings.ForcePlaceStructure(stone.X - 1, stone.Y, StructureKind.StoneWall);

        await worlds.BalloonDownAsync().ConfigureAwait(true);

        worlds.TilesFrom(stone).Should().BeLessThanOrEqualTo(3);
        (int x, int y) = ((int)MathF.Floor(worlds.Position.X / 32f), (int)MathF.Floor(worlds.Position.Y / 32f));
        overworld.Chunks.NavGrid.IsWalkable(x, y).Should().BeTrue();
    }

    [Fact]
    public async Task UpByScrollInTheCaverns_DownByTheBalloon_LandsAtTheCaveMouth()
    {
        (int X, int Y) mouth = default;
        JourneyWorlds worlds = await JourneyWorlds.StartAsync((hero, all) =>
        {
            AuthoritativeWorld overworld = all.Single(w => w.WorldId == "overworld");
            AuthoritativeWorld caverns = all.Single(w => w.WorldId == "caverns");
            (int sx, int sy) = overworld.Chunks.SpawnTile;
            mouth = JourneyWorlds.OpenGround(overworld, sx + 60, sy);
            return hero with
            {
                WorldId = "caverns",
                PositionX = caverns.DefaultSpawnWorldPosition.X,
                PositionY = caverns.DefaultSpawnWorldPosition.Y,
                ReturnWorldId = "overworld",
                ReturnPositionX = (mouth.X + 0.5f) * overworld.TileSize,
                ReturnPositionY = (mouth.Y + 0.5f) * overworld.TileSize,
                HasReturnPosition = true,
            };
        }).ConfigureAwait(true);

        worlds.ReadScroll();
        worlds.World.WorldId.Should().Be("skyhaven");
        await worlds.BalloonDownAsync().ConfigureAwait(true);

        worlds.TilesFrom(mouth).Should().BeLessThanOrEqualTo(3);
    }
}
