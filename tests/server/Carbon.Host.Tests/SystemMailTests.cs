// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items.Mail;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Letters from the game (ADR-120 D3).</summary>
public sealed class SystemMailTests
{
    public static TheoryData<DatabaseProvider> Providers => MailFixture.Providers;

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Deliver_PutsANamelessLetterInTheInbox_WhichCanBeClaimed(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        Carbon.Abstractions.Persistence.CharacterRecord ann = await f.JoinAsync(1UL, "Ann").ConfigureAwait(true);
        ItemSlot wood = new(f.Wood, 5);

        await f.PumpAsync(f.Mail.Letters.DeliverAsync(ann.Id, ann.Name, [wood])).ConfigureAwait(true);

        MailInbox inbox = await f.InboxAsync(1UL).ConfigureAwait(true);
        MailRecord letter = inbox.Mails.Should().ContainSingle().Subject;
        letter.SenderName.Should().BeEmpty();
        letter.Items.Should().Equal(wood);
        f.Sink.Last(1UL).Result.Should().Be(MailResultCode.Ok);
        (await f.RunAsync(1UL, MailRequestKind.Claim, letter.MailId).ConfigureAwait(true)).Should().Be(MailResultCode.Ok);
        f.Bag(1UL).Values.Should().Contain(wood);
    }
}
