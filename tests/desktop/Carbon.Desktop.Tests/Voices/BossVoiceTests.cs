// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Voices.Combat;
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

    [Fact]
    public void The_boss_music_does_not_change_between_630_and_650()
    {
        BossVoice voice = new(_stage.Audio);
        Frame(voice, At(630f));

        for (int i = 0; i < 4; i++)
        {
            Frame(voice, At(650f));
            voice.Engaged.Should().BeTrue("the boss has taken hold and has not gone far");
            Frame(voice, At(630f));
            voice.Engaged.Should().BeTrue();
        }
    }

    [Fact]
    public void The_boss_takes_hold_only_within_640()
    {
        BossVoice voice = new(_stage.Audio);

        Frame(voice, At(650f));

        voice.Engaged.Should().BeFalse();
    }

    [Theory]
    [InlineData(799f, true)]
    [InlineData(801f, false)]
    public void The_boss_lets_go_beyond_800(float distance, bool engaged)
    {
        BossVoice voice = new(_stage.Audio);
        Frame(voice, At(630f));

        Frame(voice, At(distance));

        voice.Engaged.Should().Be(engaged);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_boss_lets_go_when_it_is_dead_or_gone(bool dead)
    {
        BossVoice voice = new(_stage.Audio);
        Frame(voice, At(630f));

        Frame(voice, dead ? [At(650f) with { CurrentHealth = 0f }] : []);

        voice.Engaged.Should().BeFalse();
    }

    private static RemoteEntityView At(float distance) => Boss(400f) with { Position = new Vector2(distance, 0f) };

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
