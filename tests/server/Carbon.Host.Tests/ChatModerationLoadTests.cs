// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Channels;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Block lists and mutes while the saved row is still being read, or could not be read (ADR-058).</summary>
public sealed class ChatModerationLoadTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Cid = 3UL;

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
            this.Chat = new ChatParts(new ChatRules(), this.Sink, this.Store.Store, this.Time);
            this.Router = this.Chat.Router(new NoNearby());

            this.Chat.Presence.OnPlayerEntered(Bob, Guid.NewGuid(), "Bob", 102UL);
            this.Chat.Presence.OnPlayerEntered(Cid, Guid.NewGuid(), "Cid", 103UL);
            // Ann alone is read through the gate; the others have nothing stored.
            this.Store.GateNextLoad = true;
            this.Chat.Presence.OnPlayerEntered(Ann, s_annId, "Ann", 101UL);
        }

        public GatedStore Store { get; } = new();

        public TimerClock Time { get; } = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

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

    private sealed class GatedStore : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();
        private readonly Channel<PendingLoad> _loads = Channel.CreateUnbounded<PendingLoad>();
        private readonly Channel<ChatModerationRecord> _saves = Channel.CreateUnbounded<ChatModerationRecord>();
        private volatile bool _seeding;

        public GatedStore()
        {
            _db.AsyncReadGate = async ct =>
            {
                if (!this.GateNextLoad)
                {
                    return;
                }

                PendingLoad load = new();
                _ = _loads.Writer.TryWrite(load);
                ChatModerationRecord? row = await load.Task.WaitAsync(ct).ConfigureAwait(false);
                if (row is not null)
                {
                    _seeding = true;
                    try
                    {
                        await _db.ChatModeration.SaveAsync(row, ct).ConfigureAwait(false);
                    }
                    finally
                    {
                        _seeding = false;
                    }
                }
            };
            _db.AfterWriteHook = (table, _) =>
            {
                if (table != "chat_moderation" || _seeding)
                {
                    return;
                }

                ChatModerationRecord? saved = _db.ReadDirect(s_annId, static (snap, id) =>
                {
                    if (!snap.TryFindByKey<Guid, Carbon.Application.Data.Tables.Social.ChatModeration>(id, out Carbon.Application.Data.Tables.Social.ChatModeration row))
                    {
                        return null;
                    }

                    string[] names = row.BlockedNames.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                    DateTimeOffset muted = row.MutedUntilMs <= 0
                        ? DateTimeOffset.MinValue
                        : DateTimeOffset.FromUnixTimeMilliseconds(row.MutedUntilMs);
                    return new ChatModerationRecord(id, names, muted, row.MuteLevel);
                });
                if (saved is not null)
                {
                    lock (this.Saved)
                    {
                        this.Saved.Add(saved);
                    }

                    _saves.Writer.TryWrite(saved);
                }
            };
        }

        public ChatModerationStore Store => _db.ChatModeration;

        public bool GateNextLoad { get; set; }

        public List<ChatModerationRecord> Saved { get; } = [];

        public Task<PendingLoad> NextLoadAsync() => Eventually.CompletesAsync(_loads.Reader.ReadAsync().AsTask(), "a moderation load is asked for");

        public Task<ChatModerationRecord> NextSaveAsync() => Eventually.CompletesAsync(_saves.Reader.ReadAsync().AsTask(), "a moderation record is saved");

        public void Dispose() => _db.Dispose();
    }

    private sealed class CountingSink : IChatOutboundSink
    {
        public int Lines { get; private set; }

        public void SendChatMessageEvent(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, bool isOutgoing) =>
            this.Lines++;

        public void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId)
        {
        }

        public void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds)
        {
        }

        public void SendBlockedListChangedEvent(ulong connectionId, string[] names)
        {
        }
    }

    private sealed class NoNearby : INearbyPlayerQuery
    {
        public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output) => ValueTask.FromResult(false);
    }
}
