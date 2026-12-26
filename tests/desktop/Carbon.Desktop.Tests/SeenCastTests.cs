// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Another's cast as the client keeps it and tells it (ADR-153 D7, D8).</summary>
public sealed class SeenCastTests
{
    private const ulong Angler = 700UL;

    [Theory]
    [InlineData(SeenCast.Thrown, 0f, "Throw")]
    [InlineData(SeenCast.Thrown, 1f, "Wait")]
    [InlineData(SeenCast.Lying, 0f, "Wait")]
    [InlineData(SeenCast.Landed, 0f, "Bite")]
    [InlineData(SeenCast.Landed, 0.49f, "Bite")]
    [InlineData(SeenCast.Landed, 0.5f, "Lift")]
    [InlineData(SeenCast.Landed, 1.6f, "Hold")]
    [InlineData(SeenCast.Landed, 9f, "None")]
    [InlineData(SeenCast.GotAway, 0.49f, "Bite")]
    [InlineData(SeenCast.GotAway, 0.5f, "Snap")]
    [InlineData(SeenCast.Empty, 0f, "Empty")]
    [InlineData(SeenCast.CalledOff, 0f, "CalledOff")]
    [InlineData(SeenCast.None, 0f, "None")]
    public void ASeenCast_PlaysItsBiteFirst(SeenCast cast, float age, string moment) =>
        SeenCastStory.MomentOf(new RemoteCast(cast, 4, 5, Age: age), still: false).ToString().Should().Be(moment);

    [Fact]
    public void ALineFoundLying_ShowsNoLandingRing()
    {
        CastReport found = SeenCastStory.Of(new RemoteCast(SeenCast.Lying, 4, 5), still: false);
        CastBeat beat = CastStory.Of(found.Before, found.Now, found.Age, seed: 1U, still: false);

        beat.Age.Should().BeGreaterThanOrEqualTo(FishingWaterPainter.LandingSeconds);
    }

    [Fact]
    public void TheFishOfACatch_IsNotShownBeforeTheFishIsOut()
    {
        SeenCastStory.Of(new RemoteCast(SeenCast.Landed, 4, 5, ItemId: 9), still: false).ItemId.Should().Be(0U);
        SeenCastStory.Of(new RemoteCast(SeenCast.Landed, 4, 5, ItemId: 9, Age: 1f), still: false).ItemId.Should().Be(9U);
    }

    [Fact]
    public async Task ASpawnSentAgain_KeepsTheLine()
    {
        MultiplayerSession session = new(new DesktopOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        RemoteEntitySession remotes = session.Feature<RemoteEntitySession>();
        using EntitySpawn spawn = new()
        {
            NetworkId = Angler,
            Kind = EntityKind.Player,
            Name = "other",
            Radius = 8f,
            CurrentHealth = 10f,
            MaxHealth = 10f,
        };
        remotes.OnEntitySpawn(spawn);
        using AnglerSeen thrown = new() { NetworkId = Angler, Cast = SeenCast.Thrown, TileX = 4, TileY = 5 };
        remotes.OnAnglerSeen(thrown);

        remotes.OnEntitySpawn(spawn);
        using AnglerSeen lying = new() { NetworkId = Angler, Cast = SeenCast.Lying, TileX = 4, TileY = 5 };
        remotes.OnAnglerSeen(lying);

        session.RemoteEntities.Single().Cast.Should().Be(
            new RemoteCast(SeenCast.Thrown, 4, 5), "a line that is out already is not thrown or found again");
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Theory]
    [InlineData(SeenCast.None)]
    [InlineData((SeenCast)200)]
    public void AnUnknownWord_ChangesNothing(SeenCast word)
    {
        RemoteCast cast = new(SeenCast.Thrown, 4, 5, Age: 2f);

        cast.Told(word, 9, 9, 3).Should().Be(cast);
    }
}
