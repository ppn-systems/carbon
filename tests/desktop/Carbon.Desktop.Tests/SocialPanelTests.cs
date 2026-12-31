// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Elements.Bars;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls.Text;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of friends and guilds (ADR-060): pushed state, presence, tags and the rank-aware menus.</summary>
public sealed class SocialPanelTests
{
    [Fact]
    public void SocialSession_PushedState_IsSorted_AndPresenceUpdatesOneFriend()
    {
        SocialSession session = new(Outbox.Offline, static () => { });
        using FriendListChangedEvent list = new() { Friends = [Friend("Zed", false), Friend("Ann", false), Friend("Bob", true)] };
        session.OnFriendListChangedEvent(list);

        session.Snapshot.Friends.Should().Equal(new FriendEntry("Bob", true), new FriendEntry("Ann", false), new FriendEntry("Zed", false));
        int revision = session.Snapshot.Revision;

        using FriendPresenceChangedEvent presence = new() { Friend = new FriendWire { Name = "zed", IsOnline = true, Power = 14_000UL, ClassId = (HeroArchetypeClass)255 } };
        session.OnFriendPresenceChangedEvent(presence);

        session.Snapshot.Revision.Should().BeGreaterThan(revision);
        session.Snapshot.FriendsOnline.Should().Be(2);
        session.Snapshot.Friends[0].Should().Be(new FriendEntry("Bob", true));
        session.Snapshot.Friends[1].Should().Be(new FriendEntry("Zed", true, 14_000UL, 255, 0L));
    }

    [Fact]
    public void SocialSession_BlockedDirectoryAndApplications_UpdateSnapshot()
    {
        SocialSession session = new(Outbox.Offline, static () => { });
        using BlockedListChangedEvent blocked = new() { Names = ["Zara", "Adam"] };
        session.OnBlockedListChangedEvent(blocked);
        session.Snapshot.BlockedPlayersOrEmpty.Should().Equal("Adam", "Zara");

        using ListGuildsReply dir = new()
        {
            Page = 0,
            TotalGuilds = 1,
            TotalAllGuilds = 2,
            Sort = GuildDirectorySort.Rank,
            Guilds =
            [
                new GuildListingWire
                {
                    Rank = 1, Name = "Rồng Lửa", Tag = "RL", LeaderName = "Ann", MemberCount = 12, OnlineCount = 5, MaxMembers = 50,
                    TotalPower = 420_000UL, AveragePower = 35_000UL, CreatedAtUnixMs = 1_764_000_000_000L, Notice = "Welcome",
                },
            ],
            AppliedGuildTags = ["RL"],
        };
        session.OnListGuildsReply(dir);
        session.Snapshot.DirectoryOrEmpty.Entries.Should().ContainSingle();
        session.Snapshot.HasAppliedTo("rl").Should().BeTrue();
        session.Snapshot.HasAppliedTo("KN").Should().BeFalse();

        using GuildApplicationsChangedEvent apps = new()
        {
            Applicants = [new GuildApplicantWire { Name = "Cid", Power = 22_000UL, ClassId = (HeroArchetypeClass)1, IsOnline = true, AppliedAtUnixMs = 1_765_000_500_000L }],
        };
        session.OnGuildApplicationsChangedEvent(apps);
        session.Snapshot.ApplicationsOrEmpty.Should().ContainSingle().Which.Name.Should().Be("Cid");
    }

    [Fact]
    public void SocialSession_GuildInfo_SortsMembers_AndTagsReplaceOrUpdate()
    {
        SocialSession session = new(Outbox.Offline, static () => { });
        using GuildChangedEvent info = new()
        {
            Name = "Knights",
            Tag = "KN",
            MyRank = GuildRank.Officer,
            Members = [Member("Cid", GuildRank.Member, true), Member("Ann", GuildRank.Leader, false), Member("Bob", GuildRank.Officer, true)],
        };
        session.OnGuildChangedEvent(info);

        session.Snapshot.InGuild.Should().BeTrue();
        session.Snapshot.Members.Should().Equal(
            new GuildMemberEntry("Bob", GuildRank.Officer, true),
            new GuildMemberEntry("Cid", GuildRank.Member, true),
            new GuildMemberEntry("Ann", GuildRank.Leader, false));

        using GuildTagsChangedEvent all = new() { Replace = true, Tags = [Tag("Ann", "KN"), Tag("Bob", "KN")] };
        session.OnGuildTagsChangedEvent(all);
        using GuildTagsChangedEvent change = new() { Replace = false, Tags = [Tag("bob", string.Empty), Tag("Dax", "XY")] };
        session.OnGuildTagsChangedEvent(change);

        session.GetGuildTag("ann").Should().Be("KN");
        session.GetGuildTag("Bob").Should().BeEmpty();
        session.GetGuildTag("Dax").Should().Be("XY");
        session.FriendRequests.TryRequest("Bob").Should().BeFalse("nothing is sent while disconnected");
    }

    [Fact]
    public void PlayerTargetFrame_EnablesFriendAndInviteOnlyWhenTheyApply()
    {
        SocialSnapshot member = SocialSnapshot.Empty with { Friends = [new FriendEntry("Bob", true)], GuildName = "Knights", MyRank = GuildRank.Member };
        SocialSnapshot officer = member with { MyRank = GuildRank.Officer, Members = [new GuildMemberEntry("Cid", GuildRank.Member, true)] };

        PlayerTargetElement.Actions(SocialSnapshot.Empty, "Bob", string.Empty).Should().Be(0b1_0111, "Trade, Whisper, Add friend, Duel");
        PlayerTargetElement.Actions(member, "Bob", string.Empty).Should().Be(0b1_0011, "already a friend; a member cannot invite");
        PlayerTargetElement.Actions(officer, "Dax", string.Empty).Should().Be(0b1_1111);
        PlayerTargetElement.Actions(officer, "Dax", "XY").Should().Be(0b1_0111, "already in another guild");
        PlayerTargetElement.Actions(officer, "Cid", "KN").Should().Be(0b1_0111, "already in this guild");
        PlayerTargetWidget.IsEnabled(0b0101, 2).Should().BeTrue();
        PlayerTargetWidget.IsEnabled(0b0101, 1).Should().BeFalse();
    }

    [Fact]
    public void SocialWindow_ShowsTheAnswerToWhatWasDoneInIt_AndKeepsAWrongName()
    {
        SocialModalState state = new(static () => { });
        SocialModalWidget widget = new(state);
        ChatPanelState chat = new();
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.PlayerNotFound, Args = ["Old"] });
        state.OnOpened(SocialTab.Friends);
        widget.ReadAnswer(chat).Should().BeNull("an answer from before the window opened says nothing about it");
        ISocialSession social = Substitute.For<ISocialSession>();
        _ = social.FriendRequests.TryRequest("Bbo").Returns(true);
        state.AddFriendInput.IsFocused = true;
        state.AddFriendInput.SetText("Bbo");

        widget.HandleEnterPressed(social, 0L).Should().BeTrue();
        ChatLine refused = new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.PlayerNotFound, Args = ["Bbo"] };
        chat.Add(refused);
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.Announcement, Args = ["restart"] });

        widget.ReadAnswer(chat).Should().BeSameAs(refused, "news is not an answer");
        state.AddFriendInput.Text.Should().Be("Bbo");

        state.AddFriendInput.SetText("bob");
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.FriendRequestSent, Args = ["Bob"] });
        _ = widget.ReadAnswer(chat);
        state.AddFriendInput.Text.Should().BeEmpty("the accepted name is done with");
    }

    [Fact]
    public void ChatNameMenu_AddsInviteOnlyForOfficersAndTheLeader()
    {
        ChatPanelState chat = new();
        chat.Menu.Entries.Count.Should().Be(6, "Whisper, Block, Trade, Add friend, Invite to party, Report");
        chat.CanInviteToGuild = true;
        chat.Menu.Entries.Count.Should().Be(7);
    }

    [Fact]
    public void CreateLabel_AnyMachineCulture_GroupsGoldLikeTheRestOfTheUi()
    {
        System.Globalization.CultureInfo before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            SocialGuildCreatePage.CreateLabel(10_000).Should().Contain("10,000", "gold reads 10,000 everywhere, not 10.000 on a German machine");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void SocialModalLayout_IsCenteredTwoColumns_AndRoutesTabAndInputClicks()
    {
        Carbon.Graphics.Batching.Common.RectangleF window = SocialModalLayout.WindowRect(1280, 720);
        window.X.Should().BeGreaterThan(200f);
        window.Right.Should().BeLessThan(1080f);
        window.Height.Should().Be(SocialModalLayout.BaseHeight);

        SocialModalState state = new(static () => { });
        state.OnOpened(SocialTab.Friends);
        SocialModalWidget widget = new(state);
        ChatPanelState chat = new();
        SocialSession session = new(Outbox.Offline, static () => { });
        Carbon.Graphics.Batching.Common.RectangleF content = SocialModalLayout.ContentRect(in window);
        Carbon.Graphics.Batching.Common.RectangleF addInput = FriendsLayout.For(in content).AddInput;

        bool clickedInput = widget.HandleClick(session, chat, new Vector2(addInput.X + 10f, addInput.Y + 10f), 1280, 720);
        clickedInput.Should().BeTrue();
        state.IsCapturingText.Should().BeTrue();
        state.AddFriendInput.IsFocused.Should().BeTrue();

        state.AddFriendInput.AppendChar('B').Should().BeTrue();
        state.AddFriendInput.AppendChar('o').Should().BeTrue();
        state.AddFriendInput.AppendChar('b').Should().BeTrue();
        state.AddFriendInput.Text.Should().Be("Bob");

        // Switch to Guild Browser tab when guildless: marks directory refresh pending
        Carbon.Graphics.Batching.Common.RectangleF guildTab = SocialModalLayout.TabRect(in window, SocialTab.Guild);
        bool clickedGuildTab = widget.HandleClick(session, chat, new Vector2(guildTab.X + 10f, guildTab.Y + 10f), 1280, 720);
        clickedGuildTab.Should().BeTrue();
        state.ActiveTab.Should().Be(SocialTab.Guild);
        state.DirectoryRefreshPending.Should().BeTrue();
    }

    [Fact]
    public void TextFieldBuffer_SupportsVietnameseNfc_AndAsciiUpperTagFilter()
    {
        TextFieldBuffer nameInput = new(SocialLimits.MaxGuildNameLength) { IsFocused = true };
        nameInput.AppendChar('V').Should().BeTrue();
        nameInput.AppendChar('i').Should().BeTrue();
        nameInput.AppendChar('e').Should().BeTrue();
        nameInput.AppendChar('\u0323').Should().BeTrue(); // combining dot below -> NFC 'ệ'
        nameInput.AppendChar('\u0302').Should().BeTrue();
        nameInput.Backspace().Should().BeTrue();
        nameInput.Text.Should().NotBeEmpty();

        TextFieldBuffer tagInput = new(SocialLimits.MaxGuildTagLength, TextLetters.AsciiUpperAndDigits) { IsFocused = true };
        tagInput.AppendChar('r').Should().BeTrue();
        tagInput.AppendChar('l').Should().BeTrue();
        tagInput.AppendChar(' ').Should().BeFalse("guild tags disallow spaces");
        tagInput.AppendChar('ế').Should().BeFalse("guild tags are ASCII only");
        tagInput.AppendChar('9').Should().BeTrue();
        tagInput.Text.Should().Be("RL9");
    }

    [Fact]
    public void GuildCreateForm_ValidatesNameTagAndGoldBalance()
    {
        SocialGuildCreatePage.ValidateCreateForm("Ab", "RL", 50_000, 10_000, out _, out _, out string err1).Should().BeFalse();
        err1.Should().Be("social.create.name_hint");

        SocialGuildCreatePage.ValidateCreateForm("Rồng Lửa", "A", 50_000, 10_000, out _, out _, out string err2).Should().BeFalse();
        err2.Should().Be("social.create.tag_hint");

        SocialGuildCreatePage.ValidateCreateForm("Rồng Lửa", "RL", 5_000, 10_000, out _, out _, out string err3).Should().BeFalse();
        err3.Should().Be("social.create.not_enough_gold");

        SocialGuildCreatePage.ValidateCreateForm("Rồng Lửa", "rl", 10_000, 10_000, out string name, out string tag, out string errOk).Should().BeTrue();
        name.Should().Be("Rồng Lửa");
        tag.Should().Be("RL");
        errOk.Should().BeEmpty();
    }

    // A row that says nothing of the class, as the entries expected here do.
    private static FriendWire Friend(string name, bool online) => new() { Name = name, IsOnline = online, ClassId = (HeroArchetypeClass)255 };

    private static GuildMemberWire Member(string name, GuildRank rank, bool online) =>
        new() { Name = name, Rank = rank, IsOnline = online, ClassId = (HeroArchetypeClass)255 };

    private static GuildTagWire Tag(string name, string tag) => new() { Name = name, Tag = tag };
}
