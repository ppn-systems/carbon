// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Duels.C2S;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Gameplay.Duels;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A duel between two real clients.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class DuelLiveTests
{
    [Fact]
    public async Task Duel_EndsWhenOneForfeits_AndASecondChallengeIsRefused()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            // No duel starts in a town hub.
            (int x, int y) = live.SpawnTile(LiveWorld.Overworld);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x, y) }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x + 1, y) }).ConfigureAwait(true);
            await live.UntilAsync(() => alice.See(bob) is not null && bob.See(alice) is not null, "the heroes see each other").ConfigureAwait(true);
            ulong bobId = alice.See(bob)!.Value.NetworkId;
            ulong aliceId = bob.See(alice)!.Value.NetworkId;

            alice.Client.Duels.TrySend(DuelAction.Invite, bobId).Should().BeTrue();
            await live.UntilAsync(() => bob.Client.Duels.Current is { Phase: DuelPhase.Invited, Incoming: true }, "bob is challenged").ConfigureAwait(true);
            bob.Client.Duels.TrySend(DuelAction.Accept, aliceId).Should().BeTrue();
            await live.UntilAsync(
                () => alice.Client.Duels.Current?.Phase == DuelPhase.Fighting && bob.Client.Duels.Current?.Phase == DuelPhase.Fighting,
                "both fight").ConfigureAwait(true);

            alice.Client.Duels.TrySend(DuelAction.Invite, bobId).Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Duels.LastEnd.Result == DuelResult.Busy, "a second challenge is refused").ConfigureAwait(true);
            GameText.Get(DuelInteraction.ResultKey(alice.Client.Duels.LastEnd.Result)).Should().Be(GameText.Get("duel.result.busy"));
            alice.Client.Duels.Current!.Phase.Should().Be(DuelPhase.Fighting, "a refusal changes nothing");

            bob.Client.Duels.TrySend(DuelAction.Forfeit, aliceId).Should().BeTrue();
            await live.UntilAsync(
                () => alice.Client.Duels.LastEnd.Result == DuelResult.Victory && bob.Client.Duels.LastEnd.Result == DuelResult.Defeat,
                "both see how it ended").ConfigureAwait(true);

            live.ShouldHaveSent(typeof(DuelCommand));
        }
    }
}
