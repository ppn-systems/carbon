// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Rendering.World.Fishing.Painters;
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

    [Theory]
    [InlineData(SeenCast.Fighting, 0f, "Fight")]
    [InlineData(SeenCast.Fighting, 9f, "Fight")]
    [InlineData(SeenCast.Landed, 0f, "Lift")]
    [InlineData(SeenCast.Landed, 0.49f, "Lift")]
    [InlineData(SeenCast.GotAway, 0f, "Snap")]
    public void ACastSeenFighting_EndsWithoutPlayingABite(SeenCast cast, float age, string moment) =>
        SeenCastStory.MomentOf(new RemoteCast(cast, 4, 5, Age: age, AfterFight: cast != SeenCast.Fighting), still: false)
            .ToString().Should().Be(moment);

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
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        RemoteEntitySession remotes = session.Feature<RemoteEntitySession>();
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = Angler,
            Kind = EntityKind.Player,
            Name = "other",
            Radius = 8f,
            CurrentHealth = 10f,
            MaxHealth = 10f,
        };
        remotes.OnEntityEnteredViewEvent(spawn);
        using AnglerSeenEvent thrown = new() { NetworkId = Angler, Cast = SeenCast.Thrown, TileX = 4, TileY = 5 };
        remotes.OnAnglerSeenEvent(thrown);

        remotes.OnEntityEnteredViewEvent(spawn);
        using AnglerSeenEvent lying = new() { NetworkId = Angler, Cast = SeenCast.Lying, TileX = 4, TileY = 5 };
        remotes.OnAnglerSeenEvent(lying);

        session.RemoteEntities.Single().Cast.Should().Be(
            new RemoteCast(SeenCast.Thrown, 4, 5), "a line that is out already is not thrown or found again");
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task ACatchWalkedOffWith_DoesNotComeBackWhenTheyStop()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        RemoteEntitySession remotes = session.Feature<RemoteEntitySession>();
        using EntityEnteredViewEvent spawn = new() { NetworkId = Angler, Kind = EntityKind.Player, Name = "other", Radius = 8f, CurrentHealth = 10f, MaxHealth = 10f };
        remotes.OnEntityEnteredViewEvent(spawn);
        using AnglerSeenEvent landed = new() { NetworkId = Angler, Cast = SeenCast.Landed, TileX = 4, TileY = 5, ItemId = 9 };
        remotes.OnAnglerSeenEvent(landed);

        Step(session, remotes, tick: 1U, speed: 60f);
        Step(session, remotes, tick: 2U, speed: 0f);

        session.RemoteEntities.Single().Cast.Should().Be(default(RemoteCast), "the fish was put away");
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Theory]
    [InlineData(SeenCast.GotAway)]
    [InlineData(SeenCast.CalledOff)]
    public void AnEndedLine_PlaysOutBehindAWalker(SeenCast cast) => new RemoteCast(cast, 4, 5).Walked().Cast.Should().Be(cast);

    [Fact]
    public void AWalker_IsNotHeldInTheFishingPose()
    {
        CastScene bite = CastDirector.OfAnother(
            new RemoteCast(SeenCast.GotAway, 4, 5), Vector2.Zero, 32f, hasRod: true, new ImpactFeelOptions(), time: 1f);

        CastBody.OfAnother(in bite, Vector2.Zero, walking: false).Posed.Should().BeTrue();
        CastBody.OfAnother(in bite, Vector2.Zero, walking: true).Posed.Should().BeFalse();
        bite.Shows.Should().BeTrue("the line and the float still play out");
    }

    [Theory]
    [InlineData(SeenCast.None)]
    [InlineData((SeenCast)200)]
    public void AnUnknownWord_ChangesNothing(SeenCast word)
    {
        RemoteCast cast = new(SeenCast.Thrown, 4, 5, Age: 2f);

        cast.Told(word, 9, 9, 3).Should().Be(cast);
    }

    // One snapshot of the angler at this speed, then one frame.
    private static void Step(MultiplayerSession session, RemoteEntitySession remotes, uint tick, float speed)
    {
        using EntityDeltaBatchEvent batch = new()
        {
            ServerTick = tick,
            NetworkIds = new ulong[] { Angler },
            PositionsX = new float[] { 0f },
            PositionsY = new float[] { 0f },
            VelocitiesX = new float[] { speed },
            VelocitiesY = new float[] { 0f },
        };
        remotes.OnEntityDeltaBatchEvent(batch);
        session.Feature<RemoteFrameSession>().Advance(1f / 60f, PetView.Empty);
    }
}
