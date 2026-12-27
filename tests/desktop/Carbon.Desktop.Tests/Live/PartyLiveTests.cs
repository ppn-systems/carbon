// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.C2S;
using Carbon.Contracts.Social.Parties;
using Carbon.Contracts.Social.Parties.C2S;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A party (ADR-101) formed by two real clients.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class PartyLiveTests
{
    [Fact]
    public async Task Party_BothSeeBothMembers_AndPings_ButAKickByAMemberIsRefused()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            (int x, int y) = live.SpawnTile(LiveWorld.Skyhaven);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { Tile = (x, y) }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { Tile = (x + 1, y) }).ConfigureAwait(true);

            alice.Client.Parties.TrySend(PartyAction.Invite, "bob").Should().BeTrue();
            await live.UntilAsync(() => bob.Lines.Any(l => l.HasOpenOffer), "bob is invited").ConfigureAwait(true);
            bob.Client.Chat.TryAnswer(bob.Lines.First(l => l.HasOpenOffer).NoticeId, accept: true).Should().BeTrue();
            await live.UntilAsync(
                () => alice.Client.Parties.Current?.Members.Count == 2 && bob.Client.Parties.Current?.Members.Count == 2,
                "both see the party").ConfigureAwait(true);
            alice.Client.Parties.Current!.Members.Select(m => m.Name).Should().BeEquivalentTo("alice", "bob");
            alice.Client.Parties.Current.IsLeader.Should().BeTrue();
            bob.Client.Parties.Current!.IsLeader.Should().BeFalse();

            bob.Client.Parties.TryPing(x + 2, y, PartyPingKind.Go).Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Parties.Pings.Any(p => p.SenderName == "bob" && p.TileX == x + 2), "alice sees bob's ping").ConfigureAwait(true);

            bob.Client.Parties.TrySend(PartyAction.Kick, "alice").Should().BeTrue();
            await live.UntilAsync(() => bob.Lines.Any(IsPartyRefusal), "bob is refused").ConfigureAwait(true);
            ChatLineFormatter.FormatNotice(bob.Lines.Last(IsPartyRefusal)).Should().Be(GameText.Get("chat.notice.party_refused.not_leader"));
            bob.Client.Parties.Current!.Members.Count.Should().Be(2);

            live.ShouldHaveSent(typeof(PartyCommand), typeof(PartyPing), typeof(SystemNoticeAnswer));
        }
    }

    private static bool IsPartyRefusal(ChatLine line) => line.NoticeKind == SystemNoticeKind.PartyRefused;
}
