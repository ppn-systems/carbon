// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Guild;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where the guild page's cards, rows and buttons stand.</summary>
public sealed class SocialGuildLayoutTests
{
    // Height of one line of the card's small font.
    private const float LineHeight = 14f;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MemberButtons_SitUnderTheMemberLines_AndInsideTheCard(bool invites)
    {
        RectangleF content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(1280, 720));
        GuildLayout layout = GuildLayout.For(in content, invites);

        ChosenMemberActions actions = ChosenMemberActions.For(
            layout.MemberCard, new GuildMemberEntry("Other", GuildRank.Member, Online: true), GuildRank.Leader, self: false);

        actions.Whisper.Y.Should().BeGreaterThanOrEqualTo(layout.MemberCard.Y + GuildChosenMemberCard.PresenceTop + LineHeight);
        actions.Rank.Y.Should().Be(actions.Whisper.Y);
        actions.Party.Y.Should().BeGreaterThanOrEqualTo(actions.Whisper.Bottom);
        actions.Transfer.Y.Should().BeGreaterThanOrEqualTo(actions.Party.Bottom);
        actions.Kick.Bottom.Should().BeLessThanOrEqualTo(layout.MemberCard.Bottom);
    }

    [Fact]
    public void A_button_alone_in_its_row_takes_the_row()
    {
        RectangleF content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(1280, 720));
        GuildLayout layout = GuildLayout.For(in content, invites: false);

        ChosenMemberActions actions = ChosenMemberActions.For(
            layout.MemberCard, new GuildMemberEntry("Other", GuildRank.Member, Online: true), GuildRank.Member, self: false);

        actions.Whisper.Width.Should().Be(actions.Party.Width);
    }

    [Fact]
    public void Actions_StandAtTheBannersEnd_AndTheInviteCardEndsThePage()
    {
        RectangleF content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(1280, 720));
        GuildLayout layout = GuildLayout.For(in content, invites: true);

        layout.Leave.Right.Should().Be(layout.Banner.Right - 12f);
        layout.Leave.Y.Should().BeGreaterThanOrEqualTo(layout.Chat.Bottom);
        layout.Leave.Bottom.Should().BeLessThanOrEqualTo(layout.Banner.Bottom);
        layout.InviteCard.Bottom.Should().Be(content.Bottom);
        layout.MemberCard.Bottom.Should().BeLessThan(layout.InviteCard.Y);
    }

    [Fact]
    public void Roster_HasSixWholeRows()
    {
        RectangleF content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(1280, 720));
        GuildLayout layout = GuildLayout.For(in content, invites: true);

        (layout.ListCard.Width, layout.List.Height).Should().Be((362f, 274f));
        new SocialList().Rows(layout.List, 50).Range.Visible.Should().Be(6);
    }

    [Fact]
    public void Names_StartAfterTheSignColumn_AtOnePlaceInEveryList()
    {
        RectangleF row = new(100f, 0f, 300f, SocialList.RowHeight);

        SocialRow.SignRect(in row).Width.Should().Be(20f);
        SocialRow.TextX(in row).Should().BeGreaterThanOrEqualTo(SocialRow.SignRect(in row).Right);
    }

    [Theory]
    [InlineData(GuildRank.Leader, GuildRank.Member, true, false, true, true)]
    [InlineData(GuildRank.Leader, GuildRank.Officer, false, true, true, true)]
    [InlineData(GuildRank.Officer, GuildRank.Member, false, false, false, true)]
    [InlineData(GuildRank.Officer, GuildRank.Officer, false, false, false, false)]
    [InlineData(GuildRank.Member, GuildRank.Member, false, false, false, false)]
    public void Rights_OfARankOverAnother_FollowTheServerRules(
        GuildRank mine, GuildRank theirs, bool promote, bool demote, bool transfer, bool kick) =>
        GuildMemberRights.Over(mine, theirs).Should().Be(new GuildMemberRights(promote, demote, transfer, kick));
}
