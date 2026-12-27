// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Balloons;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Up from a balloon out in the country and back to the very one (ADR-187 D7, D12).</summary>
public sealed class JourneyWildBalloonTests
{
    [Fact]
    public async Task UpFromAWildBalloon_DownComesBackToIt()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        IWildBalloonSites sites = (IWildBalloonSites)worlds.World.Chunks.Generator;
        WildBalloonSite site = Enumerable.Range(0, 4)
            .Select(cell => sites.Balloons.GetCell(cell, 1))
            .First(found => found.Exists);
        _ = worlds.World.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY));
        worlds.StandOn(site.TileX - 1, site.TileY);
        worlds.Directory.StepFixedTick();
        worlds.World.Chunks.Buildings.TryGetStructure(site.TileX, site.TileY, out StructureTile standing).Should().BeTrue();
        standing.Type.Should().Be(StructureKind.AirshipBalloon);

        await worlds.InteractAsync("skyhaven", site.TileX, site.TileY).ConfigureAwait(true);
        await worlds.BalloonDownAsync().ConfigureAwait(true);

        worlds.World.WorldId.Should().Be("overworld");
        worlds.TilesFrom((site.TileX, site.TileY)).Should().BeLessThanOrEqualTo(2);
    }
}
