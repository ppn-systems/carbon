// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Parties;
using Carbon.Application.Social;
using Carbon.Application.World.Duels;
using Carbon.Application.World.PlayerTrade;
using Carbon.Combat.War;
using Carbon.Contracts.Social.Notices;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The client closes an offer by <see cref="OfferLifetimes"/>, so each server lifetime has to agree with it.</summary>
public sealed class OfferLifetimeTests
{
    [Fact]
    public void OfferLifetimes_MatchWhatTheServerEnforces()
    {
        new SocialRules().OfferLifetimeSeconds.Should().Be(OfferLifetimes.SecondsOf(SystemNoticeKind.FriendInvite))
            .And.Be(OfferLifetimes.SecondsOf(SystemNoticeKind.GuildInvite));
        new PartyRules().InviteLifetimeSeconds.Should().Be(OfferLifetimes.SecondsOf(SystemNoticeKind.PartyInvite));
        PlayerTradeTable.RequestTimeoutSeconds.Should().Be(OfferLifetimes.SecondsOf(SystemNoticeKind.TradeInvite));
        ActiveDuel.InviteSeconds.Should().Be(OfferLifetimes.SecondsOf(SystemNoticeKind.DuelInvite));
        GuildWarRules.ChallengeSeconds.Should().Be(OfferLifetimes.SecondsOf(SystemNoticeKind.GuildWarChallenge));
        GuildWarRules.SignUpSeconds.Should().Be(OfferLifetimes.SecondsOf(SystemNoticeKind.GuildWarSignUp));
    }
}
