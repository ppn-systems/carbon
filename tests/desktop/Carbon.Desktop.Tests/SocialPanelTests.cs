// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Social;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Hud.Targeting;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of friends and guilds (ADR-060): pushed state, presence, tags and the rank-aware menus.</summary>
public sealed class SocialPanelTests
{
    [Fact]
    public void SocialSession_PushedState_IsSorted_AndPresenceUpdatesOneFriend()
    {
        SocialSession session = new(() => null);
        using FriendList list = new() { Names = ["Zed", "Ann", "Bob"], Online = [0, 0, 1] };
        session.OnFriendList(list);

        session.Snapshot.Friends.Should().Equal(new FriendEntry("Bob", true), new FriendEntry("Ann", false), new FriendEntry("Zed", false));
        int revision = session.Snapshot.Revision;

        using FriendPresence presence = new() { Name = "zed", Online = true, Power = 14_000UL, ClassId = 255 };
        session.OnFriendPresence(presence);

        session.Snapshot.Revision.Should().BeGreaterThan(revision);
        session.Snapshot.FriendsOnline.Should().Be(2);
        session.Snapshot.Friends[0].Should().Be(new FriendEntry("Bob", true));
        session.Snapshot.Friends[1].Should().Be(new FriendEntry("Zed", true, 14_000UL, 255, 0L));
    }

    [Fact]
    public void SocialSession_BlockedDirectoryAndApplications_UpdateSnapshot()
    {
        SocialSession session = new(() => null);
        using BlockedList blocked = new() { Names = ["Zara", "Adam"] };
        session.OnBlockedList(blocked);
        session.Snapshot.BlockedPlayersOrEmpty.Should().Equal("Adam", "Zara");

        using GuildDirectorySync dir = new()
        {
            Page = 0,
            TotalGuilds = 1,
            TotalAllGuilds = 2,
            Sort = GuildDirectorySort.Rank,
            Ranks = [1],
            Names = ["Rồng Lửa"],
            Tags = ["RL"],
            LeaderNames = ["Ann"],
            MemberCounts = [12],
            OnlineCounts = [5],
            MaxMembers = [50],
            TotalPowers = [420_000UL],
            AveragePowers = [35_000UL],
            CreatedUnixSeconds = [1_764_000_000L],
            Notices = ["Welcome"],
            AppliedGuildTags = ["RL"],
        };
        session.OnGuildDirectorySync(dir);
        session.Snapshot.DirectoryOrEmpty.Entries.Should().ContainSingle();
        session.Snapshot.HasAppliedTo("rl").Should().BeTrue();
        session.Snapshot.HasAppliedTo("KN").Should().BeFalse();

        using GuildApplicationsSync apps = new()
        {
            ApplicantNames = ["Cid"],
            ApplicantPowers = [22_000UL],
            ApplicantClassIds = [1],
            ApplicantOnline = [1],
            AppliedUnixSeconds = [1_765_000_500L],
        };
        session.OnGuildApplicationsSync(apps);
        session.Snapshot.ApplicationsOrEmpty.Should().ContainSingle().Which.Name.Should().Be("Cid");
    }

    [Fact]
    public void SocialSession_GuildInfo_SortsMembers_AndTagsReplaceOrUpdate()
    {
        SocialSession session = new(() => null);
        using GuildInfo info = new()
        {
            Name = "Knights",
            Tag = "KN",
            MyRank = GuildRank.Officer,
            MemberNames = ["Cid", "Ann", "Bob"],
            MemberRanks = [(byte)GuildRank.Member, (byte)GuildRank.Leader, (byte)GuildRank.Officer],
            MemberOnline = [1, 0, 1],
        };
        session.OnGuildInfo(info);

        session.Snapshot.InGuild.Should().BeTrue();
        session.Snapshot.Members.Should().Equal(
            new GuildMemberEntry("Bob", GuildRank.Officer, true),
            new GuildMemberEntry("Cid", GuildRank.Member, true),
            new GuildMemberEntry("Ann", GuildRank.Leader, false));

        using GuildTagSync all = new() { Replace = true, Names = ["Ann", "Bob"], Tags = ["KN", "KN"] };
        session.OnGuildTagSync(all);
        using GuildTagSync change = new() { Replace = false, Names = ["bob", "Dax"], Tags = [string.Empty, "XY"] };
        session.OnGuildTagSync(change);

        session.GetGuildTag("ann").Should().Be("KN");
        session.GetGuildTag("Bob").Should().BeEmpty();
        session.GetGuildTag("Dax").Should().Be("XY");
        session.TryFriend(FriendAction.Request, "Bob").Should().BeFalse("nothing is sent while disconnected");
    }

    [Theory]
    [InlineData(GuildRank.Leader, GuildRank.Member, new[] { SocialMenuAction.Whisper, SocialMenuAction.Promote, SocialMenuAction.MakeLeader, SocialMenuAction.Kick })]
    [InlineData(GuildRank.Leader, GuildRank.Officer, new[] { SocialMenuAction.Whisper, SocialMenuAction.Demote, SocialMenuAction.MakeLeader, SocialMenuAction.Kick })]
    [InlineData(GuildRank.Officer, GuildRank.Member, new[] { SocialMenuAction.Whisper, SocialMenuAction.Kick })]
    [InlineData(GuildRank.Officer, GuildRank.Officer, new[] { SocialMenuAction.Whisper })]
    [InlineData(GuildRank.Member, GuildRank.Leader, new[] { SocialMenuAction.Whisper })]
    public void MemberMenu_OffersOnlyWhatTheRankAllows(GuildRank me, GuildRank member, SocialMenuAction[] expected)
    {
        SocialSnapshot snapshot = SocialSnapshot.Empty with { GuildName = "Knights", GuildTag = "KN", MyRank = me };
        Span<SocialMenuAction> items = stackalloc SocialMenuAction[8];

        int count = SocialModalWidget.MemberMenu(new GuildMemberEntry("Bob", member, Online: true), snapshot, "Ann", items);

        items[..count].ToArray().Should().Equal(expected);
        SocialModalWidget.MemberMenu(new GuildMemberEntry("ann", GuildRank.Member, true), snapshot, "Ann", items).Should().Be(0, "no actions on oneself");
    }

    [Fact]
    public void FriendMenu_WhispersAndInvitesOnlyOnlineFriends()
    {
        SocialSnapshot officer = SocialSnapshot.Empty with { GuildName = "Knights", MyRank = GuildRank.Officer, Members = [new GuildMemberEntry("Cid", GuildRank.Member, true)] };
        Span<SocialMenuAction> items = stackalloc SocialMenuAction[8];

        int online = SocialModalWidget.FriendMenu(new FriendEntry("Bob", true), officer, items);
        items[..online].ToArray().Should().Equal(SocialMenuAction.Whisper, SocialMenuAction.InviteToGuild, SocialMenuAction.RemoveFriend);

        int member = SocialModalWidget.FriendMenu(new FriendEntry("Cid", true), officer, items);
        items[..member].ToArray().Should().Equal(SocialMenuAction.Whisper, SocialMenuAction.RemoveFriend);

        int offline = SocialModalWidget.FriendMenu(new FriendEntry("Bob", false), SocialSnapshot.Empty, items);
        items[..offline].ToArray().Should().Equal(SocialMenuAction.RemoveFriend);
    }

    [Fact]
    public void PanelState_DisbandNeedsASecondClickWithinTheWindow()
    {
        SocialModalState state = new();
        state.Open(SocialTab.Guild);

        state.ArmOrConfirm().Should().BeFalse();
        state.Step(SocialModalState.ConfirmSeconds + 0.1f);
        state.ArmOrConfirm().Should().BeFalse("the first click expired");
        state.ArmOrConfirm().Should().BeTrue();

        state.OpenMenu("Bob", Vector2.Zero, [SocialMenuAction.Whisper]);
        state.Toggle();
        state.IsOpen.Should().BeFalse();
        state.IsMenuOpen.Should().BeFalse();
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
        SocialModalState state = new();
        SocialModalWidget widget = new(state);
        ChatPanelState chat = new();
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.PlayerNotFound, Args = ["Old"] });
        state.Open(SocialTab.Friends);
        widget.ReadAnswer(chat).Should().BeNull("an answer from before the window opened says nothing about it");
        ISocialSession social = Substitute.For<ISocialSession>();
        _ = social.TryFriend(FriendAction.Request, "Bbo").Returns(true);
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
        chat.MenuItemCount.Should().Be(5, "Whisper, Block, Trade, Add friend, Invite to party");
        chat.CanInviteToGuild = true;
        chat.MenuItemCount.Should().Be(6);
    }

    [Fact]
    public void CreateLabel_AnyMachineCulture_GroupsGoldLikeTheRestOfTheUi()
    {
        System.Globalization.CultureInfo before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            SocialModalWidget.CreateLabel(10_000).Should().Contain("10,000", "gold reads 10,000 everywhere, not 10.000 on a German machine");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void EmptyStateKey_EachTab_HasItsOwnLocalizedHint()
    {
        SocialModalWidget.EmptyStateKey(SocialTab.Friends).Should().Be("social.empty.friends");
        SocialModalWidget.EmptyStateKey(SocialTab.Guild).Should().Be("social.empty.guild");
        SocialModalWidget.EmptyStateKey(SocialTab.Invites).Should().Be("social.empty.invites");
        SocialModalWidget.EmptyStateKey(SocialTab.Blocked).Should().Be("social.empty.blocked");
        Carbon.Desktop.Abstractions.Localization.Localizer localizer = new(
            Carbon.Desktop.Abstractions.Localization.LocaleCatalog.Load(
                Carbon.Desktop.Abstractions.Localization.LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage("en");
        localizer.Text("social.empty.guild").Should().Contain("\n", "the hint keeps clean multi-line framing");
    }

    [Fact]
    public void SocialModalLayout_IsCenteredTwoColumns_AndRoutesTabAndInputClicks()
    {
        Carbon.Graphics.Batching.Common.RectangleF window = SocialModalLayout.WindowRect(1280, 720);
        window.X.Should().BeGreaterThan(200f);
        window.Right.Should().BeLessThan(1080f);
        window.Height.Should().Be(SocialModalLayout.BaseHeight);

        SocialModalState state = new();
        state.Open(SocialTab.Friends);
        SocialModalWidget widget = new(state);
        ChatPanelState chat = new();
        SocialSession session = new(() => null);
        float scale = SocialModalLayout.Scale(1280, 720);
        Carbon.Graphics.Batching.Common.RectangleF content = SocialModalLayout.ContentRect(in window, scale);
        SocialFriendsTab.ComputeRects(in content, scale, out _, out _, out _, out _, out _, out _, out _, out Carbon.Graphics.Batching.Common.RectangleF addInput, out _, out _);

        bool clickedInput = widget.HandleClick(session, chat, new Vector2(addInput.X + 10f, addInput.Y + 10f), 1280, 720);
        clickedInput.Should().BeTrue();
        state.IsCapturingText.Should().BeTrue();
        state.AddFriendInput.IsFocused.Should().BeTrue();

        state.AppendChar('B').Should().BeTrue();
        state.AppendChar('o').Should().BeTrue();
        state.AppendChar('b').Should().BeTrue();
        state.AddFriendInput.Text.Should().Be("Bob");

        // Switch to Guild Browser tab when guildless: marks directory refresh pending
        Carbon.Graphics.Batching.Common.RectangleF guildTab = SocialModalLayout.TabRect(in window, scale, (int)SocialTab.Guild);
        bool clickedGuildTab = widget.HandleClick(session, chat, new Vector2(guildTab.X + 10f, guildTab.Y + 10f), 1280, 720);
        clickedGuildTab.Should().BeTrue();
        state.ActiveTab.Should().Be(SocialTab.Guild);
        state.DirectoryRefreshPending.Should().BeTrue();
    }

    [Fact]
    public void SocialTextInput_SupportsVietnameseNfc_AndAsciiUpperTagFilter()
    {
        SocialTextInput nameInput = new(SocialLimits.MaxGuildNameLength) { IsFocused = true };
        nameInput.AppendChar('V').Should().BeTrue();
        nameInput.AppendChar('i').Should().BeTrue();
        nameInput.AppendChar('e').Should().BeTrue();
        nameInput.AppendChar('\u0323').Should().BeTrue(); // combining dot below -> NFC 'ệ'
        nameInput.AppendChar('\u0302').Should().BeTrue();
        nameInput.Backspace().Should().BeTrue();
        nameInput.Text.Should().NotBeEmpty();

        SocialTextInput tagInput = new(SocialLimits.MaxGuildTagLength, asciiUpperOnly: true) { IsFocused = true };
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
        SocialGuildBrowserTab.ValidateCreateForm("Ab", "RL", 50_000, 10_000, out _, out _, out string err1).Should().BeFalse();
        err1.Should().Be("social.create.name_hint");

        SocialGuildBrowserTab.ValidateCreateForm("Rồng Lửa", "A", 50_000, 10_000, out _, out _, out string err2).Should().BeFalse();
        err2.Should().Be("social.create.tag_hint");

        SocialGuildBrowserTab.ValidateCreateForm("Rồng Lửa", "RL", 5_000, 10_000, out _, out _, out string err3).Should().BeFalse();
        err3.Should().Be("social.create.not_enough_gold");

        SocialGuildBrowserTab.ValidateCreateForm("Rồng Lửa", "rl", 10_000, 10_000, out string name, out string tag, out string errOk).Should().BeTrue();
        name.Should().Be("Rồng Lửa");
        tag.Should().Be("RL");
        errOk.Should().BeEmpty();
    }
}

