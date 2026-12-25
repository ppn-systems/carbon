// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using System;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Elements;
using Carbon.Progression.Skills;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A finished training is told once, also at the next login; a cancelled one is not.</summary>
public sealed class TrainingWatchTests : IDisposable
{
    private static readonly Guid s_hero = new("11111111-1111-1111-1111-111111111111");

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"carbon-training-{Guid.NewGuid():N}.ini");
    private readonly IWorldReadModel _world = QuietWorld.For<IWorldReadModel>();

    public TrainingWatchTests()
    {
        SyncedSkillCatalog skills = new();
        _world.Skills.Returns(skills);
        _world.IsReady.Returns(true);
        _world.ActiveCharacterName.Returns("hero");
        _world.ActiveCharacterId.Returns(s_hero);
    }

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Finished_WhilePlaying_IsAnnouncedOnce()
    {
        (TrainingWatch watch, ToastFeedWidget feed) = this.Client();
        this.Training(rank: 1, target: 2);
        watch.Step(_world);

        this.Ended(rank: 2);
        watch.Step(_world);
        watch.Step(_world);

        feed.Count.Should().Be(1);
        feed.DisplayText(0).Should().Contain("2").And.NotContain("×");
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void Ended_WhileAway_IsAnnouncedAtTheNextLoginOnlyIfTheRankWasReached(int rank, int notices)
    {
        this.Training(rank: 1, target: 2);
        this.Client().Watch.Step(_world);

        this.Ended((byte)rank);
        (TrainingWatch watch, ToastFeedWidget feed) = this.Client();
        watch.Step(_world);
        (TrainingWatch again, ToastFeedWidget second) = this.Client();
        again.Step(_world);

        feed.Count.Should().Be(notices);
        second.Count.Should().Be(0);
    }

    [Fact]
    public void AnotherCharacterOfTheSameName_NeitherTakesNorForgetsTheTraining()
    {
        this.Training(rank: 1, target: 2);
        this.Client().Watch.Step(_world);

        // The same name on another server, already past that rank.
        _world.ActiveCharacterId.Returns(Guid.NewGuid());
        this.Ended(rank: 3);
        (TrainingWatch other, ToastFeedWidget none) = this.Client();
        other.Step(_world);

        _world.ActiveCharacterId.Returns(s_hero);
        this.Ended(rank: 2);
        (TrainingWatch own, ToastFeedWidget told) = this.Client();
        own.Step(_world);

        none.Count.Should().Be(0);
        told.Count.Should().Be(1);
    }

    [Fact]
    public void BeforeTheWorldIsReady_NothingIsForgotten()
    {
        this.Training(rank: 1, target: 2);
        this.Client().Watch.Step(_world);
        this.Ended(rank: 0);
        _world.IsReady.Returns(false);

        (TrainingWatch watch, _) = this.Client();
        watch.Step(_world);

        UiSettings.LoadOrDefault(_path).PendingTrainings.Should().ContainKey(s_hero.ToString("n"));
    }

    private (TrainingWatch Watch, ToastFeedWidget Feed) Client()
    {
        ToastFeedWidget feed = new();
        return (new TrainingWatch(UiSettings.LoadOrDefault(_path), feed), feed);
    }

    private void Training(byte rank, byte target)
    {
        _world.LocalTrainingSkillId.Returns(SkillCatalog.WhirlwindId);
        _world.LocalTrainingTargetRank.Returns(target);
        _world.GetSkillRank(SkillCatalog.WhirlwindId).Returns(rank);
    }

    private void Ended(byte rank)
    {
        _world.LocalTrainingSkillId.Returns((ushort)0);
        _world.LocalTrainingTargetRank.Returns((byte)0);
        _world.GetSkillRank(SkillCatalog.WhirlwindId).Returns(rank);
    }
}
