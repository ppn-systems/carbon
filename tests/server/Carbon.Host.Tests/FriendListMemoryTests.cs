// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Notices;
using Carbon.Host.Tests.Fakes;
using Carbon.Progression.Achievements;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using static Carbon.Host.Tests.Fakes.SocialDesk;

namespace Carbon.Host.Tests;

/// <summary>A friend list counts with every change the store does not hold yet (ADR-060).</summary>
public sealed class FriendListMemoryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignIn_AfterARemovalTheStoreDoesNotHold_DoesNotBringTheFriendBack(bool held)
    {
        HeldSocialStore store = new();
        SocialDesk desk = new SocialDesk(store).EnterAll();
        desk.Befriend(Ann, Bob);
        await desk.Social.Flushing.FlushAsync().ConfigureAwait(true);
        Block(store, held);
        _ = desk.Social.Requests.FriendAsync(Bob, FriendAction.Remove, "Ann").AsTask();

        desk.Reenter(Ann);

        desk.Sink.LastFriendList(Ann).Should().BeEmpty();
        (await store.RowsAsync(desk.Id(Ann)).ConfigureAwait(true)).Should().ContainSingle("the removal is still to be written");
        store.ReleaseWrites();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignIn_AfterAFriendshipTheStoreDoesNotHold_KeepsTheFriend(bool held)
    {
        HeldSocialStore store = new();
        SocialDesk desk = new SocialDesk(store).EnterAll();
        IAchievementRecorder achievements = Substitute.For<IAchievementRecorder>();
        desk.Social.Achievements = achievements;
        Block(store, held);
        desk.Befriend(Ann, Bob);
        achievements.ClearReceivedCalls();

        desk.Reenter(Ann);

        desk.Sink.LastFriendList(Ann).Should().Equal("Bob");
        achievements.Received(1).Seed(desk.Id(Ann), AchievementCounter.Friends, 1U);
        (await store.RowsAsync(desk.Id(Ann)).ConfigureAwait(true)).Should().BeEmpty("the friendship is still to be written");
        store.ReleaseWrites();
    }

    [Fact]
    public async Task Read_OvertakenByTheOtherSideRemoving_DoesNotBringTheFriendBack()
    {
        HeldSocialStore store = new();
        SocialDesk desk = new SocialDesk(store).EnterAll();
        desk.Befriend(Ann, Bob);
        await desk.Social.Flushing.FlushAsync().ConfigureAwait(true);
        desk.Leave(Ann);
        int before = desk.Sink.FriendListCount(Ann);
        TaskCompletionSource read = store.HoldNextRead();
        desk.Enter(Ann);

        await desk.Social.Requests.FriendAsync(Bob, FriendAction.Remove, "Ann").ConfigureAwait(true);
        read.SetResult();

        await Eventually.UntilAsync(() => desk.Sink.FriendListCount(Ann) > before, "Ann gets the list").ConfigureAwait(true);
        desk.Sink.LastFriendList(Ann).Should().BeEmpty();
    }

    [Fact]
    public async Task Read_ThatFailed_IsNotAnEmptyList_AndIsTriedAgainAfterThePause()
    {
        HeldSocialStore store = new();
        SocialDesk desk = new SocialDesk(store).EnterAll();
        desk.Befriend(Ann, Bob);
        await desk.Social.Flushing.FlushAsync().ConfigureAwait(true);
        desk.Leave(Ann);
        int before = desk.Sink.FriendListCount(Ann);
        store.FailReads = true;
        desk.Enter(Ann);
        await desk.Time.NextTimerAsync().ConfigureAwait(true);
        desk.Sink.FriendListCount(Ann).Should().Be(before, "the client is not told that there are none");

        store.FailReads = false;
        desk.Time.Advance(TimeSpan.FromSeconds(5));

        await Eventually.UntilAsync(() => desk.Sink.FriendListCount(Ann) > before, "the list is read again").ConfigureAwait(true);
        desk.Sink.LastFriendList(Ann).Should().Equal("Bob");
    }

    [Fact]
    public async Task Read_ThatFailed_IsTriedAgainAtTheNextRequest()
    {
        HeldSocialStore store = new();
        SocialDesk desk = new SocialDesk(store).EnterAll();
        desk.Befriend(Ann, Bob);
        await desk.Social.Flushing.FlushAsync().ConfigureAwait(true);
        desk.Leave(Ann);
        store.FailReads = true;
        desk.Enter(Ann);

        await desk.Social.Requests.FriendAsync(Ann, FriendAction.Remove, "Bob").ConfigureAwait(true);
        desk.Sink.NoticesTo(Ann).Should().EndWith(SystemNoticeKind.FriendsUnavailable)
            .And.NotContain(SystemNoticeKind.PlayerNotFound, "an unread list holds nobody to look for");

        store.FailReads = false;
        await desk.Social.Requests.FriendAsync(Ann, FriendAction.Remove, "Bob").ConfigureAwait(true);

        desk.Sink.LastFriendList(Ann).Should().BeEmpty();
        desk.Sink.NoticesTo(Ann).Should().Contain(SystemNoticeKind.FriendRemoved);
        (await store.RowsAsync(desk.Id(Ann)).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(FriendAction.Request)]
    [InlineData(FriendAction.Remove)]
    public async Task Command_WhileTheListIsBeingRead_SaysSoInsteadOfNothing(FriendAction action)
    {
        HeldSocialStore store = new();
        SocialDesk desk = new SocialDesk(store).EnterAll();
        desk.Leave(Ann);
        TaskCompletionSource read = store.HoldNextRead();
        desk.Enter(Ann);

        await desk.Social.Requests.FriendAsync(Ann, action, "Bob").ConfigureAwait(true);

        desk.Sink.NoticesTo(Ann).Should().EndWith(SystemNoticeKind.FriendsUnavailable);
        read.SetResult();
    }

    [Fact]
    public async Task Request_ToAPlayerWhoseListIsUnread_SaysSo_AndOnlyAnUnknownNameIsNotFound()
    {
        HeldSocialStore store = new();
        SocialDesk desk = new SocialDesk(store).EnterAll();
        desk.Leave(Bob);
        store.FailReads = true;
        desk.Enter(Bob);

        await desk.Social.Requests.FriendAsync(Ann, FriendAction.Request, "Bob").ConfigureAwait(true);
        desk.Sink.NoticesTo(Ann).Should().EndWith(SystemNoticeKind.FriendsUnavailable);
        await desk.Social.Requests.FriendAsync(Ann, FriendAction.Request, "Nobody").ConfigureAwait(true);
        desk.Sink.NoticesTo(Ann).Should().EndWith(SystemNoticeKind.PlayerNotFound);
    }

    [Fact]
    public async Task Accept_WhileTheRequestersListIsUnread_SaysSo_AndTheOfferStays()
    {
        HeldSocialStore store = new();
        SocialDesk desk = new SocialDesk(store).EnterAll();
        await desk.Social.Requests.FriendAsync(Ann, FriendAction.Request, "Bob").ConfigureAwait(true);
        desk.Leave(Ann);
        store.FailReads = true;
        desk.Enter(Ann);
        await desk.Time.NextTimerAsync().ConfigureAwait(true);

        desk.Chat.Answers.Answer(Bob, LastInvite(desk), accept: true);

        desk.Sink.NoticesTo(Bob).Should().EndWith([SystemNoticeKind.FriendsUnavailable, SystemNoticeKind.FriendInvite]);
        (await store.RowsAsync(desk.Id(Bob)).ConfigureAwait(true)).Should().BeEmpty("a list that was not read cannot be counted");

        store.FailReads = false;
        int before = desk.Sink.FriendListCount(Ann);
        desk.Time.Advance(TimeSpan.FromSeconds(5));
        await Eventually.UntilAsync(() => desk.Sink.FriendListCount(Ann) > before, "the list is read again").ConfigureAwait(true);
        desk.Chat.Answers.Answer(Bob, LastInvite(desk), accept: true);

        desk.Sink.LastFriendList(Ann).Should().Equal("Bob");
    }

    private static uint LastInvite(SocialDesk desk) => desk.Sink.Notices.Last(n => n.Kind == SystemNoticeKind.FriendInvite).NoticeId;

    private static void Block(HeldSocialStore store, bool held)
    {
        if (held)
        {
            store.HoldWrites();
        }
        else
        {
            store.FailWrites = true;
        }
    }
}
