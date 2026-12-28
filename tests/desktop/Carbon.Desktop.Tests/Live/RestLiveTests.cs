// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World;
using Carbon.Maps.Building.Beds;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A friend seen to lie down and get up (ADR-206 D4), with two real clients over the wire.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class RestLiveTests
{
    [Fact]
    public async Task AFriend_IsSeenInTheirBed_AndSeenToGetUp()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            (int x, int y) = live.SpawnTile(LiveWorld.Skyhaven);
            BedPlace bed = new(x + 1, y, StructureRotation.North);
            live.Place(LiveWorld.Skyhaven, bed.AnchorX, bed.AnchorY, StructureKind.WoodBed);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { Tile = (x, y) }).ConfigureAwait(true);
            await live.UntilAsync(alice.Client.Growth.TryToggleRest, "alice may ask to rest").ConfigureAwait(true);
            await live.UntilAsync(() => alice.Client.Needs.RestPicture.InBed, "alice lies in the bed").ConfigureAwait(true);

            // Bob comes into view of one who lies there already.
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { Tile = (x, y + 1) }).ConfigureAwait(true);
            await live.UntilAsync(() => bob.See(alice) is { Rest.InBed: true }, "bob sees alice in the bed").ConfigureAwait(true);
            RestPicture seen = bob.See(alice)!.Value.Rest;
            seen.Mode.Should().Be(RestMode.Sleeping);
            seen.Bed.Should().Be(bed);

            await live.UntilAsync(alice.Client.Growth.TryToggleRest, "alice may ask to get up").ConfigureAwait(true);
            await live.UntilAsync(
                () => bob.See(alice) is { Rest.InBed: false, Rest.Mode: RestMode.None }, "bob sees alice up").ConfigureAwait(true);
        }
    }
}
