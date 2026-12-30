// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Chat;
using Carbon.Application.Chat.RateLimiting;
using Carbon.Contracts.Social.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Per-player chat rate limit and mute escalation (ADR-058).</summary>
public sealed class ChatRateStateTests
{
    private static readonly DateTimeOffset s_t0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly ChatRules s_rules = new();

    [Fact]
    public void Check_FiveLinesInTenSeconds_AreAllowed_AndTheSixthIsRateLimited()
    {
        ChatRateLimiter state = new();
        for (int i = 0; i < 5; i++)
        {
            state.Check(ChatChannel.Nearby, s_t0, s_rules, out _).Should().Be(ChatRateDecision.Allowed);
        }

        state.Check(ChatChannel.Nearby, s_t0, s_rules, out bool muted).Should().Be(ChatRateDecision.RateLimited);
        muted.Should().BeFalse();
    }

    [Fact]
    public void Check_TokensRefill_OverTheBucketPeriod()
    {
        ChatRateLimiter state = new();
        for (int i = 0; i < 5; i++)
        {
            _ = state.Check(ChatChannel.Nearby, s_t0, s_rules, out _);
        }

        // 5 lines / 10 s: one token back every 2 s.
        state.Check(ChatChannel.Nearby, s_t0.AddSeconds(1.9), s_rules, out _).Should().Be(ChatRateDecision.RateLimited);
        state.Check(ChatChannel.Nearby, s_t0.AddSeconds(2.1), s_rules, out _).Should().Be(ChatRateDecision.Allowed);
    }

    [Fact]
    public void Check_World_AllowsOneLinePerFiveSeconds_WithoutBlockingOtherChannels()
    {
        ChatRateLimiter state = new();
        state.Check(ChatChannel.World, s_t0, s_rules, out _).Should().Be(ChatRateDecision.Allowed);
        state.Check(ChatChannel.World, s_t0.AddSeconds(4), s_rules, out _).Should().Be(ChatRateDecision.RateLimited);
        state.Check(ChatChannel.Whisper, s_t0.AddSeconds(4), s_rules, out _).Should().Be(ChatRateDecision.Allowed);
        state.Check(ChatChannel.World, s_t0.AddSeconds(5.1), s_rules, out _).Should().Be(ChatRateDecision.Allowed);
    }

    [Fact]
    public void Check_ThreeViolations_Mute_ThenTheMuteEscalates()
    {
        ChatRateLimiter state = new();
        DateTimeOffset now = s_t0;
        _ = state.Check(ChatChannel.World, now, s_rules, out _);
        state.Check(ChatChannel.World, now, s_rules, out _).Should().Be(ChatRateDecision.RateLimited);
        state.Check(ChatChannel.World, now, s_rules, out _).Should().Be(ChatRateDecision.RateLimited);
        state.Check(ChatChannel.World, now, s_rules, out bool started).Should().Be(ChatRateDecision.Muted);

        started.Should().BeTrue();
        state.MuteLevel.Should().Be(1);
        state.MutedUntil.Should().Be(now.AddSeconds(30));
        state.Check(ChatChannel.Nearby, now.AddSeconds(29), s_rules, out started).Should().Be(ChatRateDecision.Muted);
        started.Should().BeFalse("an ongoing mute is not a new one");

        // Offend again right after the first mute: the second step (120 s).
        now = now.AddSeconds(31);
        _ = state.Check(ChatChannel.World, now, s_rules, out _);
        _ = state.Check(ChatChannel.World, now, s_rules, out _);
        _ = state.Check(ChatChannel.World, now, s_rules, out _);
        state.Check(ChatChannel.World, now, s_rules, out started).Should().Be(ChatRateDecision.Muted);
        started.Should().BeTrue();
        state.MuteLevel.Should().Be(2);
        state.MutedUntil.Should().Be(now.AddSeconds(120));
    }

    [Fact]
    public void Check_AfterTheResetPeriod_TheEscalationStartsOver()
    {
        ChatRateLimiter state = new();
        state.Restore(s_t0, muteLevel: 3);
        DateTimeOffset later = s_t0.AddSeconds(s_rules.MuteResetSeconds + 1);
        _ = state.Check(ChatChannel.World, later, s_rules, out _);
        _ = state.Check(ChatChannel.World, later, s_rules, out _);
        _ = state.Check(ChatChannel.World, later, s_rules, out _);
        state.Check(ChatChannel.World, later, s_rules, out _).Should().Be(ChatRateDecision.Muted);

        state.MuteLevel.Should().Be(1);
        state.MutedUntil.Should().Be(later.AddSeconds(30));
    }

    [Fact]
    public void Check_ViolationsSpreadBeyondTheWindow_DoNotMute()
    {
        ChatRateLimiter state = new();
        DateTimeOffset now = s_t0;
        _ = state.Check(ChatChannel.World, now, s_rules, out _);
        for (int i = 0; i < 6; i++)
        {
            // Each violation lands 31 s after the previous one: the window restarts every time.
            now = now.AddSeconds(31);
            _ = state.Check(ChatChannel.World, now, s_rules, out _); // allowed (refilled)
            state.Check(ChatChannel.World, now, s_rules, out _).Should().Be(ChatRateDecision.RateLimited);
        }

        state.MuteLevel.Should().Be(0);
    }
}
