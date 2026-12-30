// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Contracts.Social.Chat;
using Carbon.Host.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using static Carbon.Host.Tests.Fakes.SocialDesk;

namespace Carbon.Host.Tests;

/// <summary>Block lists and mutes the store does not hold yet (ADR-058).</summary>
public sealed class ChatModerationWriteTests : IDisposable
{
    private readonly HeldModerationStore _store;
    private readonly SocialDesk _desk;

    public ChatModerationWriteTests()
    {
        _store = new HeldModerationStore();
        _desk = new SocialDesk(moderation: _store.Store).EnterAll();
    }

    public void Dispose() => _store.Dispose();

    [Fact]
    public async Task Block_WhoseWriteFails_SurvivesAReentry_AndIsStoredOnceTheStoreRecovers()
    {
        _store.FailWrites = true;
        await _desk.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: true).ConfigureAwait(true);

        _desk.Reenter(Ann);

        _desk.Chat.BlockLists.IsBlocking(Ann, "Bob").Should().BeTrue();
        await _desk.Time.NextTimerAsync().ConfigureAwait(true);
        _store.FailWrites = false;
        _desk.Time.Advance(TimeSpan.FromSeconds(5));
        await this.StoredAsync(Ann, row => row is { BlockedNames: ["Bob"] }).ConfigureAwait(true);
    }

    [Fact]
    public async Task Block_WhoseWriteIsStillRunning_SurvivesAReentry()
    {
        TaskCompletionSource write = _store.HoldNextWrite();
        Task block = _desk.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: true).AsTask();

        _desk.Reenter(Ann);

        _desk.Chat.BlockLists.IsBlocking(Ann, "Bob").Should().BeTrue();
        write.SetResult();
        await block.ConfigureAwait(true);
        await this.StoredAsync(Ann, row => row is { BlockedNames: ["Bob"] }).ConfigureAwait(true);
    }

    [Fact]
    public async Task Mute_WhoseWriteFails_SurvivesAReentry_AndIsStoredOnceTheStoreRecovers()
    {
        _store.FailWrites = true;
        (await _desk.Chat.Moderator.MutePlayerAsync("Ann", TimeSpan.FromHours(1)).ConfigureAwait(true)).Should().BeTrue();

        _desk.Reenter(Ann);
        ChatRouter router = _desk.Chat.Router(new NobodyNearby());
        await router.SubmitAsync(Ann, ChatChannel.World, null, "hello").ConfigureAwait(true);

        _desk.Sink.Lines.Should().BeEmpty("the mute still applies");
        await _desk.Time.NextTimerAsync().ConfigureAwait(true);
        _store.FailWrites = false;
        _desk.Time.Advance(TimeSpan.FromSeconds(5));
        await this.StoredAsync(Ann, row => row is not null).ConfigureAwait(true);
    }

    [Fact]
    public async Task TwoBlocks_WithTheFirstWriteHeld_EndWithBothStored()
    {
        TaskCompletionSource write = _store.HoldNextWrite();
        Task first = _desk.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: true).AsTask();
        Task second = _desk.Chat.BlockLists.SetBlockedAsync(Ann, "Cid", block: true).AsTask();

        write.SetResult();
        await Task.WhenAll(first, second).ConfigureAwait(true);

        await this.StoredAsync(Ann, row => row is { BlockedNames.Count: 2 }).ConfigureAwait(true);
    }

    [Fact]
    public async Task Changes_WhileTheStoreFailsEveryWrite_ReturnAtOnce()
    {
        _store.FailWrites = true;

        await Eventually.CompletesAsync(_desk.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: true).AsTask(), "the moderation write ends").ConfigureAwait(true);
        await Eventually.CompletesAsync(_desk.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: false).AsTask(), "the moderation write ends").ConfigureAwait(true);
        await Eventually.CompletesAsync(_desk.Chat.Moderator.MutePlayerAsync("Ann", TimeSpan.FromHours(1)), "the moderation write ends").ConfigureAwait(true);
    }

    private Task StoredAsync(ulong connection, Func<ChatModerationRecord?, bool> holds) => Eventually.UntilAsync(
        () => holds(_store.Store.LoadAsync(_desk.Id(connection)).GetAwaiter().GetResult()),
        "the store holds the newest state");

    private sealed class NobodyNearby : INearbyPlayerQuery
    {
        public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, System.Collections.Generic.List<ulong> output) =>
            ValueTask.FromResult(false);
    }
}
