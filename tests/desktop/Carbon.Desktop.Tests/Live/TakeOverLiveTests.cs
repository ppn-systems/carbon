// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Chat;
using FluentAssertions;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Nalix.Runtime.Extensions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>One hero entered by two real clients (ADR-138).</summary>
[Collection(LiveHostGroup.Name)]
public sealed class TakeOverLiveTests
{
    [Fact]
    public async Task SecondClient_TakesTheHero_AndTheOlderIsTold_StaysAway_AndAPartyFormsWithTheNewOne()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            (int x, int y) = live.SpawnTile(LiveWorld.Skyhaven);
            LiveHeroClient older = await live.JoinAsync("alice", new HeroSeed { Tile = (x, y) }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { Tile = (x + 1, y) }).ConfigureAwait(true);

            LiveHeroClient newer = await live.EnterAgainAsync(0).ConfigureAwait(true);

            await live.UntilAsync(
                () => older.Client.LinkState == SessionLinkState.PlayedElsewhere && older.Lines.Any(IsTakeOver),
                "the older client is told").ConfigureAwait(true);
            ConnectionBannerWidget.TextKey(older.Client.LinkState).Should().Be("net.banner.played_elsewhere");
            ChatLineFormatter.FormatNotice(older.Lines.First(IsTakeOver)).Should().Be(GameText.Get("chat.notice.entered_elsewhere"));

            // Longer than the first waits of a reconnect, counted in client frames.
            int frames = 0;
            await live.UntilAsync(() => ++frames > 150, "five seconds of play").ConfigureAwait(true);
            older.Client.LinkState.Should().Be(SessionLinkState.PlayedElsewhere);
            newer.Client.LinkState.Should().Be(SessionLinkState.Online, "the two do not throw each other out in turn");
            older.Client.ConnectionLabel.Should().Be(GameText.Get("net.status_offline"), "the server closed it and it stays closed");

            bob.Client.Parties.TrySend(PartyAction.Invite, "alice").Should().BeTrue();
            await live.UntilAsync(() => newer.Lines.Any(l => l.HasOpenOffer), "the new connection is invited").ConfigureAwait(true);
            newer.Client.Chat.TryAnswer(newer.Lines.First(l => l.HasOpenOffer).NoticeId, accept: true).Should().BeTrue();
            await live.UntilAsync(
                () => bob.Client.Parties.Current?.Members.Count == 2 && newer.Client.Parties.Current?.Members.Count == 2,
                "both see the party").ConfigureAwait(true);
            bob.Client.Parties.Current!.Members.Select(m => m.Name).Should().BeEquivalentTo("alice", "bob");
        }
    }

    [Fact]
    public async Task Notice_WhileTheFirstBagIsOnItsWay_StillHoldsOnceTheEntryIsDone()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            int told = 0;
            live.Server.Sent.Arrives = async context =>
            {
                if (context.Packet is InventoryRequest && Interlocked.Exchange(ref told, 1) == 0)
                {
                    using PacketScope<SystemNotice> lease = PacketFactory<SystemNotice>.Acquire();
                    SystemNotice notice = lease.Value;
                    notice.Kind = SystemNoticeKind.EnteredElsewhere;
                    notice.Args = [];
                    notice.NoticeId = 0U;
                    notice.ServerTick = 0UL;
                    await context.Connection.SendAsync(
                        notice, enableEncrypt: context.Connection.Algorithm != CipherSuiteType.None).ConfigureAwait(false);
                }
            };

            // The notice comes before the bag, so the entry ends after it.
            LiveHeroClient hero = await live.JoinAsync("alice", new HeroSeed { Tile = live.SpawnTile(LiveWorld.Skyhaven) }).ConfigureAwait(true);
            told.Should().Be(1);
            live.Server.DropConnections();
            int frames = 0;
            await live.UntilAsync(() => ++frames > 150, "five seconds of play").ConfigureAwait(true);

            hero.Client.LinkState.Should().Be(SessionLinkState.PlayedElsewhere);
            live.Server.ConnectionCount.Should().Be(0, "the client does not come back to take the hero from the newer one");
        }
    }

    private static bool IsTakeOver(ChatLine line) => line.NoticeKind == SystemNoticeKind.EnteredElsewhere;
}
