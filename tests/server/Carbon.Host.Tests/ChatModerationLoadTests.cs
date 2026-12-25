// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Block lists and mutes while the saved row is still being read, or could not be read (ADR-058).</summary>
public sealed class ChatModerationLoadTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Cid = 3UL;

    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(10);
    private static readonly Guid s_annId = Guid.NewGuid();

    [Fact]
    public async Task Block_BeforeTheListIsLoaded_WritesNothingThenAddsToTheStoredList()
    {
        Harness h = new();
        PendingLoad load = await h.Store.NextLoadAsync().ConfigureAwait(true);

        await h.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: true).ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "hello").ConfigureAwait(true);

        h.Store.Saved.Should().BeEmpty("the stored list was not read yet");
        h.Sink.Lines.Should().Be(1, "no message waits for the load");
        h.Chat.BlockLists.IsBlocking(Ann, "Bob").Should().BeTrue();

        await load.SucceedAsync(Row(["Cid"])).ConfigureAwait(true);
        ChatModerationRecord saved = await h.Store.NextSaveAsync().ConfigureAwait(true);

        saved.BlockedNames.Should().BeEquivalentTo(["Bob", "Cid"]);
    }

    [Fact]
    public async Task Unblock_BeforeTheListIsLoaded_StaysUnblockedWhenItArrives()
    {
        Harness h = new();
        PendingLoad load = await h.Store.NextLoadAsync().ConfigureAwait(true);

        await h.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: false).ConfigureAwait(true);
        await load.SucceedAsync(Row(["Bob", "Cid"])).ConfigureAwait(true);
        ChatModerationRecord saved = await h.Store.NextSaveAsync().ConfigureAwait(true);

        saved.BlockedNames.Should().Equal("Cid");
        h.Chat.BlockLists.IsBlocking(Ann, "Bob").Should().BeFalse();
    }

    [Fact]
    public async Task Unmute_BeforeTheRowIsLoaded_StaysUnmutedWhenItArrives()
    {
        Harness h = new();
        PendingLoad load = await h.Store.NextLoadAsync().ConfigureAwait(true);

        (await h.Chat.Moderator.UnmutePlayerAsync("Ann").ConfigureAwait(true)).Should().BeTrue();
        h.Store.Saved.Should().BeEmpty("the stored row was not read yet");
        await load.SucceedAsync(new ChatModerationRecord(s_annId, [], h.Time.GetUtcNow().AddHours(1), 2)).ConfigureAwait(true);
        ChatModerationRecord saved = await h.Store.NextSaveAsync().ConfigureAwait(true);

        saved.MutedUntilUtc.Should().Be(DateTimeOffset.MinValue);
        saved.MuteLevel.Should().Be(0);
    }

    [Fact]
    public async Task Load_ThatFailed_IsTriedAgainAfterAPause_AndNothingIsWrittenBefore()
    {
        Harness h = new();
        PendingLoad first = await h.Store.NextLoadAsync().ConfigureAwait(true);

        await first.FailAsync().ConfigureAwait(true);
        await h.Time.NextTimerAsync().ConfigureAwait(true);
        await h.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: true).ConfigureAwait(true);
        h.Store.Saved.Should().BeEmpty();
        h.Chat.BlockLists.IsBlocking(Ann, "Bob").Should().BeTrue("memory protects the player meanwhile");

        h.Time.Advance(TimeSpan.FromMinutes(1));
        PendingLoad second = await h.Store.NextLoadAsync().ConfigureAwait(true);
        await second.SucceedAsync(Row(["Cid"])).ConfigureAwait(true);
        ChatModerationRecord saved = await h.Store.NextSaveAsync().ConfigureAwait(true);

        saved.BlockedNames.Should().BeEquivalentTo(["Bob", "Cid"]);
    }

    [Fact]
    public async Task Block_ByAPlayerWhoLeftBeforeTheLoadEnded_IsStillWritten()
    {
        Harness h = new();
        PendingLoad load = await h.Store.NextLoadAsync().ConfigureAwait(true);

        await h.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: true).ConfigureAwait(true);
        h.Chat.Presence.OnPlayerLeft(Ann);
        await load.SucceedAsync(Row(["Cid"])).ConfigureAwait(true);
        ChatModerationRecord saved = await h.Store.NextSaveAsync().ConfigureAwait(true);

        saved.BlockedNames.Should().BeEquivalentTo(["Bob", "Cid"]);
    }

    private static ChatModerationRecord Row(string[] blocked) => new(s_annId, blocked, DateTimeOffset.MinValue, 0);

    private sealed class Harness
    {
        public Harness()
        {
            this.Chat = new ChatParts(new ChatRules(), this.Sink, this.Store, () => 1UL, this.Time);
            this.Router = this.Chat.Router(new NoNearby());

            // Ann alone is read through the gate; the others have nothing stored.
            this.Store.Gated = s_annId;
            this.Chat.Presence.OnPlayerEntered(Bob, Guid.NewGuid(), "Bob", 102UL);
            this.Chat.Presence.OnPlayerEntered(Cid, Guid.NewGuid(), "Cid", 103UL);
            this.Chat.Presence.OnPlayerEntered(Ann, s_annId, "Ann", 101UL);
        }

        public GatedStore Store { get; } = new();

        public TimerClock Time { get; } = new();

        public CountingSink Sink { get; } = new();

        public ChatParts Chat { get; }

        public ChatRouter Router { get; }
    }

    private sealed class PendingLoad
    {
        private readonly TaskCompletionSource<ChatModerationRecord?> _result = new();

        public Task<ChatModerationRecord?> Task => _result.Task;

        // Completed from the pool, without a synchronization context, so what waits for the row runs before this returns.
        public Task SucceedAsync(ChatModerationRecord? record) => System.Threading.Tasks.Task.Run(() => _result.SetResult(record));

        public Task FailAsync() => System.Threading.Tasks.Task.Run(() => _result.SetException(new IOException("store down")));
    }

    private sealed class GatedStore : IChatModerationStore
    {
        private readonly Channel<PendingLoad> _loads = Channel.CreateUnbounded<PendingLoad>();
        private readonly Channel<ChatModerationRecord> _saves = Channel.CreateUnbounded<ChatModerationRecord>();

        public Guid Gated { get; set; }

        public List<ChatModerationRecord> Saved { get; } = [];

        public Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
        {
            if (characterId != this.Gated)
            {
                return Task.FromResult<ChatModerationRecord?>(null);
            }

            PendingLoad load = new();
            _ = _loads.Writer.TryWrite(load);
            return load.Task;
        }

        public Task SaveAsync(ChatModerationRecord record, CancellationToken ct = default)
        {
            lock (this.Saved)
            {
                this.Saved.Add(record);
            }

            _ = _saves.Writer.TryWrite(record);
            return Task.CompletedTask;
        }

        public Task<PendingLoad> NextLoadAsync() => _loads.Reader.ReadAsync().AsTask().WaitAsync(s_limit);

        public Task<ChatModerationRecord> NextSaveAsync() => _saves.Reader.ReadAsync().AsTask().WaitAsync(s_limit);
    }

    // A clock whose delays end only when the test moves it.
    private sealed class TimerClock : TimeProvider
    {
        private readonly List<ManualTimer> _timers = [];
        private readonly Channel<bool> _armed = Channel.CreateUnbounded<bool>();
        private DateTimeOffset _now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            ManualTimer timer = new(callback, state, _now + dueTime);
            lock (_timers)
            {
                _timers.Add(timer);
            }

            _ = _armed.Writer.TryWrite(true);
            return timer;
        }

        // A pause follows a failed load: it arms a timer.
        public Task NextTimerAsync() => _armed.Reader.ReadAsync().AsTask().WaitAsync(s_limit);

        public void Advance(TimeSpan by)
        {
            _now += by;
            ManualTimer[] due;
            lock (_timers)
            {
                due = [.. _timers.Where(t => t.Due <= _now)];
                _ = _timers.RemoveAll(t => t.Due <= _now);
            }

            foreach (ManualTimer timer in due)
            {
                timer.Fire();
            }
        }

        private sealed class ManualTimer(TimerCallback callback, object? state, DateTimeOffset due) : ITimer
        {
            private bool _disposed;

            public DateTimeOffset Due => due;

            public void Fire()
            {
                if (!_disposed)
                {
                    callback(state);
                }
            }

            public bool Change(TimeSpan dueTime, TimeSpan period) => !_disposed;

            public void Dispose() => _disposed = true;

            public ValueTask DisposeAsync()
            {
                this.Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class CountingSink : IChatOutboundSink
    {
        public int Lines { get; private set; }

        public void SendChatMessage(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, ulong serverTick, bool isOutgoing) =>
            this.Lines++;

        public void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick)
        {
        }

        public void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds)
        {
        }

        public void SendBlockedList(ulong connectionId, string[] names)
        {
        }
    }

    private sealed class NoNearby : INearbyPlayerQuery
    {
        public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output) => ValueTask.FromResult(false);
    }
}
