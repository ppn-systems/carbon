// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Contracts.Common;
using Carbon.Desktop.Networking.Player.Activities;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client's one fishing action (ADR-083): cast at water, reel the line, show only what the server said.</summary>
public sealed class FishingSessionTests
{
    private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(1337UL));
    private readonly List<string> _sent = [];
    private readonly List<string> _refusals = [];
    private OpStatus _answer = OpStatus.Ok;

    public FishingSessionTests()
    {
        _world.LayTile(1, 0, new MapTile(BiomeKind.ShallowWater, WaterDepth.ToElevation(0.02f), 0.5f, 0.5f, false, 0));
        _world.LayTile(2, 0, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
    }

    [Fact]
    public void TryAct_AtWaterWithNoLine_CastsAtThatTile()
    {
        FishingSession fishing = this.Session();

        fishing.TryAct(this.Centre(1), _world).Should().BeTrue();

        _sent.Should().Equal("cast 1 0");
        fishing.View.IsActive.Should().BeFalse("the line shows when the server says it is out");
    }

    [Fact]
    public void TryAct_AtLandWithNoLine_IsLeftToTheOrdinarySwing()
    {
        FishingSession fishing = this.Session();

        fishing.TryAct(this.Centre(2), _world).Should().BeFalse();

        _sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(FishingPhase.Waiting)]
    [InlineData(FishingPhase.Bite)]
    public void TryAct_WithALineOut_ReelsWhereverItPoints(FishingPhase phase)
    {
        FishingSession fishing = this.Session();
        Push(fishing, phase);

        fishing.TryAct(this.Centre(2), _world).Should().BeTrue();

        _sent.Should().Equal("reel");
    }

    [Theory]
    [InlineData(FishingPhase.Missed, "fishing.missed")]
    [InlineData(FishingPhase.Cancelled, "fishing.cancelled")]
    [InlineData(FishingPhase.Caught, null)]
    public void OnStatus_TheCastEnded_SaysHowUnlessTheGainDoes(FishingPhase end, string? said)
    {
        FishingSession fishing = this.Session();
        Push(fishing, FishingPhase.Waiting);

        Push(fishing, end);
        Push(fishing, end);

        string[] expected = said is null ? [] : [said];
        _refusals.Should().Equal(expected);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "fishing.bag_full")]
    public void OnStatus_Caught_SaysSoOnlyWhenTheFishCouldNotFit(bool room, string? said)
    {
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.BagLimit];
        Array.Fill(bag, new ItemSlot(5U, 99));
        if (room)
        {
            bag[3] = ItemSlot.Empty;
        }

        FishingSession fishing = new((_, _) => Task.FromResult(OpStatus.Ok), () => Task.FromResult(OpStatus.Ok), (_, _, _) => Task.FromResult(OpStatus.Ok), _refusals.Add, () => bag, _ => 99);
        Push(fishing, FishingPhase.Waiting);
        Push(fishing, FishingPhase.Bite);

        Push(fishing, FishingPhase.Caught);

        string[] expected = said is null ? [] : [said];
        _refusals.Should().Equal(expected);
    }

    [Theory]
    [InlineData(FishingPhase.Caught)]
    [InlineData(FishingPhase.Missed)]
    [InlineData(FishingPhase.Cancelled)]
    public void OnStatus_TheCastEnded_TakesTheLineAway(FishingPhase end)
    {
        FishingSession fishing = this.Session();
        Push(fishing, FishingPhase.Waiting);
        fishing.View.Should().Be(new Carbon.Desktop.Abstractions.World.Views.FishingView(FishingPhase.Waiting, 1, 0));

        Push(fishing, end);

        fishing.View.IsActive.Should().BeFalse();
    }

    [Fact]
    public void OnStatus_Caught_KeepsTheFishThePacketNames()
    {
        FishingSession fishing = this.Session();
        Push(fishing, FishingPhase.Waiting);

        using FishingChangedEvent status = new() { Phase = FishingPhase.Caught, TileX = 1, TileY = 0, ItemId = 374 };
        fishing.OnStatus(status);

        fishing.View.ItemId.Should().Be(374U);
        fishing.View.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Reset_WithALineOut_ForgetsIt()
    {
        FishingSession fishing = this.Session();
        Push(fishing, FishingPhase.Bite);

        fishing.Reset();

        fishing.View.IsActive.Should().BeFalse();
    }

    [Theory]
    [InlineData(OpStatus.OutOfRange, "fishing.out_of_reach")]
    [InlineData(OpStatus.Forbidden, "fishing.refused")]
    [InlineData(OpStatus.RateLimited, "net.rate_limited")]
    [InlineData(OpStatus.Conflict, null)]
    [InlineData(OpStatus.Ok, null)]
    public void TryAct_TheServerAnswers_OnlyARefusalIsSaid(OpStatus answer, string? notice)
    {
        _answer = answer;

        _ = this.Session().TryAct(this.Centre(1), _world);

        _refusals.Should().Equal(notice is null ? [] : [notice]);
    }

    private static void Push(FishingSession fishing, FishingPhase phase)
    {
        using FishingChangedEvent status = new() { Phase = phase, TileX = 1, TileY = 0 };
        fishing.OnStatus(status);
    }

    private Vector2 Centre(int tileX) => new((tileX + 0.5f) * _world.TileSize, 0.5f * _world.TileSize);

    private FishingSession Session() => new(
        (x, y) =>
        {
            _sent.Add($"cast {x} {y}");
            return Task.FromResult(_answer);
        },
        () =>
        {
            _sent.Add("reel");
            return Task.FromResult(_answer);
        },
        (_, _, _) => Task.FromResult(_answer),
        _refusals.Add);
}
