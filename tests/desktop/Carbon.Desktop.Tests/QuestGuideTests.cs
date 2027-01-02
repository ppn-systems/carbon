// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Common.Labels;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Player;
using Carbon.App.Networking.Player.Activities;
using Carbon.Contracts.Adventures.Quests.S2C;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where the client marks a quest's goal (ADR-122 D3).</summary>
public sealed class QuestGuideTests
{
    private const ulong Seed = 1337UL;

    private static readonly ProceduralWorldGenerator s_overworld = new(Seed);

    private static Vector2 Spawn => new(s_overworld.SpawnTile.X, s_overworld.SpawnTile.Y);

    [Fact]
    public async Task Reach_MarksTheNearestAreaOfTheBiome()
    {
        QuestGuide guide = new();
        QuestDefinition quest = Quest(QuestGoalKind.Reach, "AncientForest");

        QuestMarker marker = await Found(guide, s_overworld, quest, Spawn).ConfigureAwait(true);

        marker.Kind.Should().Be(QuestMarkerKind.Area);
        marker.Biome.Should().Be(BiomeKind.AncientForest);
        s_overworld.SampleTile(marker.TileX, marker.TileY).Biome.Should().Be(BiomeKind.AncientForest);
    }

    [Fact]
    public async Task ACavernGoal_MarksTheNearestCaveEntrance()
    {
        QuestMarker marker = await Found(new QuestGuide(), s_overworld, Quest(QuestGoalKind.Kill, "blood_bat", "Cavern"), Spawn).ConfigureAwait(true);

        s_overworld.Caves.TryFindNearest((int)Spawn.X, (int)Spawn.Y, 8, out CaveEntranceSite site).Should().BeTrue();
        marker.Should().Be(new QuestMarker(site.TileX, site.TileY, QuestMarkerKind.Cave));
    }

    [Theory]
    [InlineData(QuestGoalKind.Kill)]
    [InlineData(QuestGoalKind.Boss)]
    public void AGoalIsGuidedByItsList_WhateverItsKind(QuestGoalKind kind) =>
        QuestGuide.Goal(Quest(kind, "x", "Savanna")).Should().Be((BiomeAreaSearch.Bit(BiomeKind.Savanna), false));

    [Fact]
    public void AGoalWithNoPlace_IsNotMarked()
    {
        QuestGuide guide = new();

        guide.TryGet(s_overworld, Quest(QuestGoalKind.Gather, "wood_log"), Spawn, out _).Should().BeFalse();
        guide.TryGet(new SkyhavenGenerator(), Quest(QuestGoalKind.Gather, "wood_log"), Vector2.Zero, out _).Should().BeFalse();
        guide.Pending.Should().BeSameAs(Task.CompletedTask);
    }

    [Fact]
    public async Task ABounty_MarksTheNearestVillage()
    {
        QuestMarker marker = await Found(new QuestGuide(), s_overworld, Quest(QuestGoalKind.Bounty, string.Empty), Spawn).ConfigureAwait(true);

        s_overworld.Landmarks.TryFindNearestVillage((int)Spawn.X, (int)Spawn.Y, 8, out PointOfInterest village).Should().BeTrue();
        marker.Should().Be(new QuestMarker(village.TileX, village.TileY, QuestMarkerKind.Village));
    }

    [Theory]
    [InlineData(QuestGoalKind.Outpost)]
    [InlineData(QuestGoalKind.Treasure)]
    [InlineData(QuestGoalKind.SeaChest)]
    public void AGoalWhosePlaceTheClientCannotKnow_IsNotMarked(QuestGoalKind kind)
    {
        QuestGuide guide = new();

        guide.TryGet(s_overworld, Quest(kind, string.Empty), Spawn, out _).Should().BeFalse();
        guide.Pending.Should().BeSameAs(Task.CompletedTask);
    }

    [Fact]
    public void TheAnswersOfTheStatus_ReachTheView()
    {
        QuestSession session = new(Outbox.Offline, new SyncedQuestCatalog(), new SyncedNpcCatalog(), new SessionFeedback(new Lock()), new ReplicatedWorld(), new LocalAvatar(new ReplicatedWorld()));
        using QuestChangedEvent status = new() { FirstEmber = 1, Confession = 2, Embers = 1, RootFire = 2 };

        session.OnStatus(status);

        session.View.Answers.Should().Be(new QuestAnswers(1, 2, 1, 2));
    }

    [Fact]
    public void InSkyhaven_AnOverworldGoal_MarksThePortal()
    {
        QuestGuide guide = new();

        guide.TryGet(new SkyhavenGenerator(), Quest(QuestGoalKind.Reach, "AncientForest"), Vector2.Zero, out QuestMarker marker)
            .Should().BeTrue();

        marker.Kind.Should().Be(QuestMarkerKind.Portal);
    }

    [Fact]
    public async Task TheGoal_IsSearchedAgainOnlyAfterTwoHundredTiles_OrOnArrival()
    {
        QuestGuide guide = new();
        QuestDefinition quest = Quest(QuestGoalKind.Reach, "AncientForest");
        QuestMarker marker = await Found(guide, s_overworld, quest, Spawn).ConfigureAwait(true);
        Vector2 area = new(marker.TileX, marker.TileY);
        Vector2 away = Spawn + (Vector2.Normalize(Spawn - area) * 150f);
        // Spawn may lie in the area, which starts another search.
        await guide.Pending.ConfigureAwait(true);
        Task first = guide.Pending;

        guide.TryGet(s_overworld, quest, away, out _);
        guide.Pending.Should().BeSameAs(first, "150 tiles is not far enough");

        guide.TryGet(s_overworld, quest, area, out _);
        Task arrived = guide.Pending;
        arrived.Should().NotBeSameAs(first, "the player stands in the area and the goal is unfinished");
        await arrived.ConfigureAwait(true);
        QuestMarker here = await Found(guide, s_overworld, quest, area).ConfigureAwait(true);
        guide.Pending.Should().BeSameAs(arrived, "one search per arrival, not one per frame");

        guide.TryGet(s_overworld, quest, new Vector2(here.TileX, here.TileY) + new Vector2(QuestGuide.SearchAgainTiles + 30f, 0f), out _);
        guide.Pending.Should().NotBeSameAs(arrived);
    }

    [Fact]
    public async Task AnotherQuestOrWorld_DropsTheMark()
    {
        QuestGuide guide = new();
        QuestDefinition quest = Quest(QuestGoalKind.Reach, "AncientForest");
        QuestMarker old = await Found(guide, s_overworld, quest, Spawn).ConfigureAwait(true);

        // The new search may be done before TryGet reads it: there is no mark yet or the new one, never the old one.
        if (guide.TryGet(s_overworld, Quest(QuestGoalKind.Reach, "Savanna"), Spawn, out QuestMarker marker))
        {
            marker.Should().NotBe(old, "the old quest's mark is gone");
            s_overworld.SampleTile(marker.TileX, marker.TileY).Biome.Should().Be(BiomeKind.Savanna);
        }

        old = await Found(guide, s_overworld, quest, Spawn).ConfigureAwait(true);
        ProceduralWorldGenerator other = new(Seed + 1);
        if (guide.TryGet(other, quest, Spawn, out marker))
        {
            marker.Should().NotBe(old, "the old world's mark is gone");
            other.SampleTile(marker.TileX, marker.TileY).Biome.Should().Be(BiomeKind.AncientForest);
        }
    }

    [Fact]
    public void AFinishedGoal_HasNoMark()
    {
        QuestSession session = new(Outbox.Offline, new SyncedQuestCatalog(), new SyncedNpcCatalog(), new SessionFeedback(new Lock()), new ReplicatedWorld(), new LocalAvatar(new ReplicatedWorld()));
        QuestCatalog chain = QuestCatalog.Embedded;
        int reach = 0;
        while (chain[reach].Id != "deep_forest")
        {
            reach++;
        }

        using QuestChangedEvent status = new() { Completed = checked((ushort)reach), Accepted = true, Progress = 0 };
        session.OnStatus(status);
        session.TryGetMarker(new SkyhavenGenerator(), Vector2.Zero, out _).Should().BeTrue();

        status.Progress = (uint)chain[reach].Count;
        session.OnStatus(status);
        session.TryGetMarker(new SkyhavenGenerator(), Vector2.Zero, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(1f, 0f, 1184f, 360f)]
    [InlineData(0f, -1f, 640f, 140f)]
    [InlineData(-1f, 0f, 96f, 360f)]
    public void TheEdgeArrow_SitsWhereTheWayLeavesTheScreen(float x, float y, float atX, float atY)
    {
        Vector2 at = EdgeArrow.Place(new Vector2(640f, 360f), new Vector2(x, y), 1280, 720);

        at.X.Should().BeApproximately(atX, 0.01f);
        at.Y.Should().BeApproximately(atY, 0.01f);
    }

    private static QuestDefinition Quest(QuestGoalKind kind, string target, params string[] guide) =>
        new() { Id = "test", Kind = kind, Target = target, Count = 1, Guide = guide };

    private static async Task<QuestMarker> Found(QuestGuide guide, IWorldGenerator generator, QuestDefinition quest, Vector2 player)
    {
        _ = guide.TryGet(generator, quest, player, out _);
        await guide.Pending.ConfigureAwait(true);
        guide.TryGet(generator, quest, player, out QuestMarker marker).Should().BeTrue();
        return marker;
    }
}
