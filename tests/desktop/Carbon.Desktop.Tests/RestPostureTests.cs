// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Core.Companions;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>How a figure goes into its bed and out of it (ADR-206 D2).</summary>
public sealed class RestPostureTests
{
    private const float Tile = 32f;

    private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(1337UL), Tile);
    private readonly Vector2 _body = new(10f, 20f);

    public RestPostureTests()
    {
        _world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        _world.Buildings.ForcePlaceStructure(2, 3, StructureKind.WoodBed);
    }

    [Fact]
    public void ToldAsleep_GoesIntoTheBedOverAShortWhile()
    {
        RestPosture posture = Asleep();

        posture.Advance(RestPosture.LieDownSeconds / 2f, walking: false, still: false);
        RestPicture half = posture.Picture(_world, _body);
        posture.Advance(RestPosture.LieDownSeconds, walking: false, still: false);
        RestPicture lying = posture.Picture(_world, _body);

        half.Settle.Should().BeApproximately(0.5f, 0.001f);
        half.Anchor(Tile).Should().Be(Vector2.Lerp(_body, lying.BedCentre(Tile), half.Eased));
        lying.Settle.Should().Be(1f);
        lying.Anchor(Tile).Should().Be(new Vector2(2.5f * Tile, 4f * Tile));
    }

    [Fact]
    public void ThePlateOfASleeper_HangsOverTheBed_NotOverTheFace()
    {
        RestPosture posture = Asleep();
        Vector2 standing = new(10f, -25f);
        posture.Advance(1f, walking: false, still: false);

        Vector2 over = posture.Picture(_world, _body).Over(standing, Tile, clearance: 4f);

        over.Should().Be(new Vector2(2.5f * Tile, (3f * Tile) - 4f));
        default(RestPicture).Over(standing, Tile, clearance: 4f).Should().Be(standing);
    }

    [Fact]
    public void JustTold_NamesTheBed_BeforeTheFigureHasBegunToSettle()
    {
        RestPicture picture = Asleep().Picture(_world, _body);

        picture.Settle.Should().Be(0f);
        (picture.Bed.AnchorX, picture.Bed.AnchorY).Should().Be((2, 3));
    }

    [Fact]
    public void ToldAwake_KeepsTheBedUntilOutOfIt()
    {
        RestPosture posture = Asleep();
        posture.Advance(1f, walking: false, still: false);

        using RestChangedEvent awake = new() { Mode = RestMode.None };
        posture.Told(awake);
        posture.Advance(RestPosture.GetUpSeconds / 2f, walking: false, still: false);

        RestPicture leaving = posture.Picture(_world, _body);
        leaving.InBed.Should().BeTrue();
        leaving.Bed.AnchorX.Should().Be(2);
        posture.Advance(RestPosture.GetUpSeconds, walking: false, still: false);
        posture.Picture(_world, _body).InBed.Should().BeFalse();
        posture.IsIdle.Should().BeTrue();
    }

    [Fact]
    public void SeenToWalk_IsOutOfBedWhateverWasTold()
    {
        RestPosture posture = Asleep();
        posture.Advance(1f, walking: false, still: false);

        posture.Advance(1f, walking: true, still: false);

        posture.Picture(_world, _body).InBed.Should().BeFalse();
    }

    [Fact]
    public void WithReducedMotion_IsInTheBedAtOnce()
    {
        RestPosture posture = Asleep();

        posture.Advance(0.001f, walking: false, still: true);

        posture.Picture(_world, _body).Settle.Should().Be(1f);
    }

    [Fact]
    public void ABedThatIsNotThere_HoldsNobody()
    {
        RestPosture posture = new();
        using RestChangedEvent asleep = new() { Mode = RestMode.Sleeping, BedTileX = 9, BedTileY = 9 };
        posture.Told(asleep);
        posture.Advance(1f, walking: false, still: false);

        RestPicture picture = posture.Picture(_world, _body);

        picture.InBed.Should().BeFalse();
        picture.Anchor(Tile).Should().Be(_body);
    }

    private static RestPosture Asleep()
    {
        RestPosture posture = new();
        using RestChangedEvent asleep = new() { Mode = RestMode.Sleeping, BedTileX = 2, BedTileY = 3 };
        posture.Told(asleep);
        return posture;
    }
}
