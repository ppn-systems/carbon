// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items.Mail;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Mail judges a letter by the same block list and mute as chat (ADR-110, ADR-058).</summary>
public sealed class MailModerationTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Letter_ToSomeoneWhoseBlockIsNotStored_IsRefused(bool beforeTheListWasRead)
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        CharacterRecord ann = await f.JoinAsync(Ann, "Ann", gold: 100L).ConfigureAwait(true);
        CharacterRecord bob = await f.JoinAsync(Bob, "Bob").ConfigureAwait(true);
        f.Chat.Presence.OnPlayerEntered(Ann, ann.Id, "Ann", 101UL);
        TaskCompletionSource? read = beforeTheListWasRead ? f.Moderation.HoldNextRead() : null;
        f.Chat.Presence.OnPlayerEntered(Bob, bob.Id, "Bob", 102UL);
        f.Moderation.FailWrites = true;
        await f.Chat.BlockLists.SetBlockedAsync(Bob, "Ann", block: true).ConfigureAwait(true);

        MailResultCode result = await f.SendAsync(Ann, "Bob", gold: 1L).ConfigureAwait(true);

        result.Should().Be(MailResultCode.InboxFull);
        read?.SetResult();
    }

    [Fact]
    public async Task Letter_FromSomeoneWhoseMuteIsNotStored_IsRefused()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        CharacterRecord ann = await f.JoinAsync(Ann, "Ann", gold: 100L).ConfigureAwait(true);
        _ = await f.JoinAsync(Bob, "Bob").ConfigureAwait(true);
        f.Chat.Presence.OnPlayerEntered(Ann, ann.Id, "Ann", 101UL);
        f.Moderation.FailWrites = true;
        (await f.Chat.Moderator.MutePlayerAsync("Ann", TimeSpan.FromHours(1)).ConfigureAwait(true)).Should().BeTrue();

        MailResultCode result = await f.SendAsync(Ann, "Bob", text: "hello").ConfigureAwait(true);

        result.Should().Be(MailResultCode.Muted);
    }

    [Fact]
    public async Task Letter_WithModerationThatCannotBeRead_IsAnsweredAsAStorageFailure()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        _ = await f.JoinAsync(Ann, "Ann", gold: 100L).ConfigureAwait(true);
        _ = await f.JoinAsync(Bob, "Bob").ConfigureAwait(true);
        f.Moderation.FailReads = true;

        MailResultCode result = await f.SendAsync(Ann, "Bob", gold: 1L).ConfigureAwait(true);

        result.Should().Be(MailResultCode.StorageFailed);
    }
}
