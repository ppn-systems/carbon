// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Audio;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class BossVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Dies_AfterTheBossLeftView_PlaysItsDeathOnce()
    {
        BossVoice voice = new(_stage.Audio);
        Frame(voice, Boss(400f));
        _ = _stage.Heard();
        Frame(voice);

        bool first = voice.Dies(77, Vector2.Zero);
        bool second = voice.Dies(77, Vector2.Zero);

        (first, second).Should().Be((true, false));
        _stage.Heard().Should().Equal("boss_death");
    }

    [Fact]
    public void Settle_AWoundedBossInReach_IsEngaged()
    {
        BossVoice voice = new(_stage.Audio);

        Frame(voice, Boss(400f));

        voice.Engaged.Should().BeTrue();
        _stage.Heard().Should().Equal("boss_roar");
    }

    [Fact]
    public void Settle_ABossThatLeavesAndReturns_RoarsOnce()
    {
        BossVoice voice = new(_stage.Audio);
        Frame(voice, Boss(400f));
        _ = _stage.Heard();

        Frame(voice);
        Frame(voice, Boss(400f));

        _stage.Heard().Should().BeEmpty();
    }

    [Fact]
    public void Settle_TheNearerOfTwoChanging_RoarsOnceForEach()
    {
        BossVoice voice = new(_stage.Audio);
        RemoteEntityView first = Boss(400f);
        RemoteEntityView second = first with { NetworkId = 78, Position = new Vector2(200f, 0f) };
        Frame(voice, first, second);
        int both = _stage.Heard().Length;
        Frame(voice, first with { Position = new Vector2(300f, 0f) }, second);
        both += _stage.Heard().Length;

        Frame(voice, first, second);
        Frame(voice, first with { Position = new Vector2(300f, 0f) }, second);

        both.Should().Be(2);
        _stage.Heard().Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Observe_APhaseThatFellWhileTheBossWasOutOfSight_IsNoNews(bool linkDropped)
    {
        BossVoice voice = new(_stage.Audio);
        Frame(voice, Boss(900f));
        _ = _stage.Heard();
        if (linkDropped)
        {
            voice.ForgetSight();
        }

        Frame(voice);
        Frame(voice, Boss(400f));

        _stage.Heard().Should().BeEmpty();
    }

    [Fact]
    public void ForgetSight_WhileEngaged_LetsGoOfTheFight()
    {
        BossVoice voice = new(_stage.Audio);
        Frame(voice, Boss(400f));

        voice.ForgetSight();

        voice.Engaged.Should().BeFalse();
    }

    [Fact]
    public void Forget_AfterAJourney_TheBossRoarsAnew()
    {
        BossVoice voice = new(_stage.Audio);
        Frame(voice, Boss(400f));
        _ = _stage.Heard();

        voice.Forget();
        Frame(voice, Boss(400f));

        _stage.Heard().Should().Equal("boss_roar");
    }

    private static void Frame(BossVoice voice, params RemoteEntityView[] seen)
    {
        voice.Look();
        foreach (RemoteEntityView entity in seen)
        {
            voice.Observe(in entity, Vector2.Zero);
        }

        voice.Settle();
    }

    private static RemoteEntityView Boss(float health) =>
        new(77, EntityKind.Monster, "boss", new Vector2(100f, 0f), Vector2.Zero, 20f, health, 1000f, Rank: MonsterRank.Boss);
}
