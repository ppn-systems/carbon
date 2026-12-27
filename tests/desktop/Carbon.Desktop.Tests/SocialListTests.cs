// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The scrolling lists of the social window: the wheel moves them, and only a drawn row can be pressed.</summary>
public sealed class SocialListTests
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int Count = 30;

    private readonly ISocialSession _social = Substitute.For<ISocialSession>();
    private readonly SocialModalState _state = new(static () => { });
    private readonly ChatPanelState _chat = new();
    private readonly SocialModalWidget _widget;
    private readonly RectangleF _content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(Width, Height));

    public SocialListTests() => _widget = new SocialModalWidget(_state);

    public enum Listing
    {
        Friends,
        Members,
        Directory,
        Offers,
        Applications,
        Blocked,
    }

    [Theory]
    [InlineData(Listing.Friends)]
    [InlineData(Listing.Members)]
    [InlineData(Listing.Directory)]
    [InlineData(Listing.Offers)]
    [InlineData(Listing.Applications)]
    [InlineData(Listing.Blocked)]
    public void Wheel_DownShowsLaterRows_AndStopsAtBothEnds(Listing listing)
    {
        (SocialList list, Vector2 at) = this.Open(listing);

        this.Turn(1, at);
        list.Range.First.Should().Be(1);

        this.Turn(1_000, at);
        list.Range.First.Should().Be(list.Range.Max).And.BeGreaterThan(1);

        this.Turn(-1_000, at);
        list.Range.First.Should().Be(0);
    }

    [Fact]
    public void Click_UnderTheLastDrawnRow_PressesNothing()
    {
        IChatSession chatSession = Substitute.For<IChatSession>();
        (SocialList list, _) = this.Open(Listing.Blocked);
        RectangleF rows = BlockedLayout.For(in _content).List;
        float under = rows.Y + (list.Range.Visible * SocialList.Pitch) + 9f;
        under.Should().BeLessThan(rows.Bottom, "the strip must be tall enough to hold the top of a button");

        // Sweep the strip across the width: the next row's Unblock button would sit at its right end.
        for (float x = rows.X; x < rows.Right - 10f; x += 4f)
        {
            _ = _widget.HandleClick(_social, _chat, new Vector2(x, under), Width, Height, chatSession);
        }

        _ = chatSession.DidNotReceiveWithAnyArgs().TrySetBlocked(default!, default);
    }

    [Fact]
    public void AnotherTab_StartsItsListAtTheTop()
    {
        (SocialList list, Vector2 at) = this.Open(Listing.Blocked);
        this.Turn(3, at);

        _state.SelectTab(SocialTab.Friends);
        this.Turn(0, at);
        _state.SelectTab(SocialTab.Blocked);
        this.Turn(0, at);

        list.Range.First.Should().Be(0);
    }

    private void Turn(int notches, Vector2 at) => _ = _widget.HandleScroll(notches, at, Width, Height, _chat);

    private (SocialList List, Vector2 At) Open(Listing listing)
    {
        string[] names = [.. Enumerable.Range(0, Count).Select(i => $"player{i}")];
        SocialSnapshot guild = SocialSnapshot.Empty with
        {
            GuildName = "Knights",
            GuildTag = "KN",
            MyRank = GuildRank.Leader,
            Members = [.. names.Select(name => new GuildMemberEntry(name, GuildRank.Member, Online: true))],
            GuildApplications = [.. names.Select(name => new GuildApplicationEntry(name, 1UL, 1, true, 0L))],
        };
        (SocialTab tab, SocialSnapshot snapshot) = listing switch
        {
            Listing.Friends => (SocialTab.Friends, SocialSnapshot.Empty with { Friends = [.. names.Select(name => new FriendEntry(name, Online: true))] }),
            Listing.Members => (SocialTab.Guild, guild),
            Listing.Directory => (SocialTab.Guild, SocialSnapshot.Empty with
            {
                Directory = new GuildDirectorySnapshot(
                    0, Count, Count, GuildDirectorySort.Rank,
                    [.. names.Select((name, i) => new GuildDirectoryEntry((ushort)(i + 1), name, $"T{i}", "Ann", 1, 1, 50, 1UL, 1UL, 0L, string.Empty))], []),
            }),
            Listing.Offers => (SocialTab.Invites, SocialSnapshot.Empty),
            Listing.Applications => (SocialTab.Invites, guild),
            Listing.Blocked => (SocialTab.Blocked, SocialSnapshot.Empty with { BlockedPlayers = names }),
            _ => throw new ArgumentOutOfRangeException(nameof(listing)),
        };

        _social.Snapshot.Returns(snapshot);
        _social.GetGuildTag(Arg.Any<string>()).Returns(string.Empty);
        for (int i = 0; listing == Listing.Offers && i < Count; i++)
        {
            _chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.FriendInvite, NoticeId = (uint)i + 1U, Args = [names[i]] });
        }

        _state.OnOpened(tab);
        _widget.Update(_social, _chat, "Me", 0f);

        float body = listing == Listing.Members ? 130f
            : listing == Listing.Directory ? 110f
            : listing == Listing.Applications ? InvitesLayout.For(in _content).Applications.Y - _content.Y + 20f
            : 90f;
        float x = _content.X + 40f;
        SocialList list = listing switch
        {
            Listing.Friends => _widget.Friends.List,
            Listing.Members => _widget.Guild.Members.List,
            Listing.Directory => _widget.Browser.Directory.List,
            Listing.Offers => _widget.Invites.Offers,
            Listing.Applications => _widget.Invites.Applications,
            Listing.Blocked => _widget.Blocked.List,
            _ => throw new ArgumentOutOfRangeException(nameof(listing)),
        };
        Vector2 at = new(x, _content.Y + body);

        // The first turn sizes the list from what it holds.
        this.Turn(0, at);
        return (list, at);
    }
}
