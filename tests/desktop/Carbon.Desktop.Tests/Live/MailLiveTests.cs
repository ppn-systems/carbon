// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Items.Mail.C2S;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A letter (ADR-110) sent by one real client and claimed by another.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class MailLiveTests
{
    // Skyhaven's mailbox.
    private const int MailboxX = -5;
    private const int MailboxY = 2;

    [Fact]
    public async Task Mail_CarriesGoldAndItemsToTheOtherClient_AndAnUnknownNameIsSaid()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint log = live.Item("wood_log");
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { Tile = (MailboxX, MailboxY + 1), Gold = 10_000, Bag = bag => bag.SetSlot(0, new ItemSlot(log, 10)) }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { Tile = (MailboxX + 1, MailboxY + 1) }).ConfigureAwait(true);

            alice.Client.Mail.TryOpen().Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Mail.Active is not null, "alice's mail opens").ConfigureAwait(true);
            alice.Client.Mail.TrySend(new MailDraft("nobody", "hi", 100, [], [], [])).Should().BeTrue();
            MailReply refused = await ReplyAsync(live, alice).ConfigureAwait(true);
            MailText.Reply(refused).Should().Be(GameText.Get("mail.error.unknown_recipient"));
            alice.Client.LocalPlayerGold.Should().Be(10_000, "a refused letter costs nothing");

            alice.Client.Mail.TrySend(new MailDraft("bob", "for the roof", 100, [0], [(ushort)log], [10])).Should().BeTrue();
            (await ReplyAsync(live, alice).ConfigureAwait(true)).Result.Should().Be(MailResultCode.Ok);
            await live.UntilAsync(() => alice.Count(log) == 0 && bob.Client.Mail.Unread == 1, "the logs left and bob is told").ConfigureAwait(true);
            alice.Client.LocalPlayerGold.Should().BeLessThanOrEqualTo(9_900);

            bob.Client.Mail.TryOpen().Should().BeTrue();
            await live.UntilAsync(() => bob.Client.Mail.Active?.Letters.Count == 1, "bob reads it").ConfigureAwait(true);
            MailEntry letter = bob.Client.Mail.Active!.Letters[0];
            (letter.Sender, letter.Text, letter.Gold).Should().Be(("alice", "for the roof", 100L));
            letter.Items.Should().ContainSingle().Which.Quantity.Should().Be(10);
            bob.Client.Mail.TryClaim(letter.Id).Should().BeTrue();
            await live.UntilAsync(() => bob.Count(log) == 10 && bob.Client.LocalPlayerGold == 100, "bob has the parcel").ConfigureAwait(true);

            live.ShouldHaveSent(typeof(ListMail), typeof(SendMail), typeof(ClaimMail));
        }
    }

    // The reply to a command; an arrival notice is not one.
    private static async Task<MailReply> ReplyAsync(LiveWorld live, LiveHeroClient hero)
    {
        MailReply reply = default;
        await live.UntilAsync(
            () => hero.Client.Mail.TryTakeReply(out reply) && reply.Request == MailRequestKind.Send,
            "the letter is answered").ConfigureAwait(true);
        return reply;
    }
}
