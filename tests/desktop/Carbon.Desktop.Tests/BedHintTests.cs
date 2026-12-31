// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Beds;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a bed says of the rest key (ADR-206 D1, D3).</summary>
public sealed class BedHintTests
{
    private const ulong Conn = 963UL;
    private const float Tile = 32f;
    private const int BedX = 1200;
    private const int BedY = -6000;

    // Where a hero stands around the bed: on both sides of the last tile of reach, from both of its tiles.
    public static TheoryData<float, float> Places() => new()
    {
        { 0f, -1.59f },
        { 0f, -1.61f },
        { 0f, 2.59f },
        { 0f, 2.61f },
        { 1.59f, 0f },
        { 1.61f, 0f },
        { -1.59f, 1f },
        { -1.61f, 1f },
        { 1.1f, -1.1f },
        { 1.2f, -1.2f },
    };

    [Theory]
    [MemberData(nameof(Places))]
    public void TheHint_AndTheServer_AgreeOnWhoIsInReach(float tilesEast, float tilesSouth)
    {
        AuthoritativeWorld world = WorldWithABed();
        Vector2 position = new((BedX + 0.5f + tilesEast) * Tile, (BedY + 0.5f + tilesSouth) * Tile);
        world.TryEnterWorld(Conn, Character(position)).Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        Vector2 stands = world.Simulation.Entities.GetTransform(hero!.Entity).Position;
        SubstituteWorldSession session = Session(world, stands);

        bool offered = new RestPromptBuilder(session, session, session, session, session, ((IWorldReadModel)session).Season).TryOffer(null, out RestOffer offer, out _);
        world.Features.SurvivalRequests.TrySetResting(Conn, true).Should().Be(OpStatus.Ok);

        (offered && offer == RestOffer.LieDown).Should().Be(hero.RestMode == RestMode.Sleeping);
    }

    [Fact]
    public void ABedSomeoneLiesIn_SaysSo()
    {
        SubstituteWorldSession session = Session(WorldWithABed(), Beside());
        session.Inner.RemoteEntities.Returns(new List<RemoteEntityView> { Lying(new BedPlace(BedX, BedY, StructureRotation.North)) });

        new RestPromptBuilder(session, session, session, session, session, ((IWorldReadModel)session).Season).TryOffer(null, out RestOffer offer, out BedPlace bed).Should().BeTrue();

        offer.Should().Be(RestOffer.Taken);
        bed.Should().Be(new BedPlace(BedX, BedY, StructureRotation.North));
    }

    [Fact]
    public void TheHeroAsleep_IsOfferedToGetUp()
    {
        SubstituteWorldSession session = Session(WorldWithABed(), Beside());
        BedPlace bed = new(BedX, BedY, StructureRotation.North);
        session.Inner.Needs.RestPicture.Returns(new RestPicture(RestMode.Sleeping, bed, 1f, Beside()));

        new RestPromptBuilder(session, session, session, session, session, ((IWorldReadModel)session).Season).TryOffer(null, out RestOffer offer, out BedPlace shown).Should().BeTrue();

        (offer, shown).Should().Be((RestOffer.GetUp, bed));
    }

    [Theory]
    [InlineData("sits")]
    [InlineData("tower")]
    [InlineData("flies")]
    public void NoHint_WhereTheKeyWouldNotLieTheHeroDown(string why)
    {
        SubstituteWorldSession session = Session(WorldWithABed(), Beside());
        switch (why)
        {
            case "sits":
                session.Inner.Needs.RestPicture.Returns(new RestPicture(RestMode.Sitting, default, 0f, Beside()));
                break;
            case "tower":
                session.WorldId = "tower";
                break;
            default:
                session.Inner.IsLocalPlayerFlying.Returns(true);
                break;
        }

        new RestPromptBuilder(session, session, session, session, session, ((IWorldReadModel)session).Season).TryOffer(null, out _, out _).Should().BeFalse();
    }

    [Fact]
    public void OnTheWarfield_TheBedStillOffersARest()
    {
        SubstituteWorldSession session = Session(WorldWithABed(), Beside());
        session.WorldId = "warfield";

        new RestPromptBuilder(session, session, session, session, session, ((IWorldReadModel)session).Season).TryOffer(null, out RestOffer offer, out _).Should().BeTrue();

        offer.Should().Be(RestOffer.LieDown);
    }

    private static Vector2 Beside() => new((BedX - 0.5f) * Tile, (BedY + 0.5f) * Tile);

    private static RemoteEntityView Lying(BedPlace bed) =>
        new(7UL, EntityKind.Player, "other", Vector2.Zero, Vector2.Zero, 7f, 100f, 100f, Rest: new RestPicture(RestMode.Sleeping, bed, 1f, Vector2.Zero));

    private static SubstituteWorldSession Session(AuthoritativeWorld world, Vector2 hero)
    {
        SubstituteWorldSession session = new() { WorldId = world.WorldId };
        session.Inner.IsReady.Returns(true);
        session.Inner.ChunkWorld.Returns(world.Chunks);
        session.Inner.Simulation.Returns(new WorldSimulation());
        session.Inner.LocalPlayerInterpolatedPosition.Returns(hero);
        session.Inner.Foods.Returns(new SyncedFoodCatalog());
        return session;
    }

    // Open ground far from the spawn with one bed on two tiles, its head to the north.
    private static AuthoritativeWorld WorldWithABed()
    {
        AuthoritativeWorld world = TestWorld.Create(new TestSinks());
        for (int y = BedY - 4; y <= BedY + 4; y++)
        {
            for (int x = BedX - 4; x <= BedX + 4; x++)
            {
                world.Chunks.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }

        for (int part = 0; part < 2; part++)
        {
            world.Chunks.Buildings.ForcePlaceStructure(BedX, BedY + part, StructureKind.WoodBed);
            world.Chunks.Records.SetRecord(BedX, BedY + part, new StructureRecord(0, 0, (byte)part, StructureRotation.North, StructureKind.None));
        }

        return world;
    }

    private static CharacterRecord Character(Vector2 at) => new(
        Guid.NewGuid(), Guid.NewGuid(), "Sleeper", 1, default, at.X, at.Y, 100f, 100f, 0,
        InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), ManualClock.DefaultStart);
}
