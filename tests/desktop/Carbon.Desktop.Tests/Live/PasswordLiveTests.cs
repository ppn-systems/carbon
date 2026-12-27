// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Contracts.Identity.Passwords.C2S;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Session;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A password change (ADR-127) with a second real client signed in to the same account.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class PasswordLiveTests
{
    [Fact]
    public async Task PasswordChange_DisconnectsTheOtherDevice_AndKeepsTheOneThatMadeIt()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            (int x, int y) = live.SpawnTile(LiveWorld.Skyhaven);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { Tile = (x, y) }).ConfigureAwait(true);
            MultiplayerSession other = await live.SignInAgainAsync(0).ConfigureAwait(true);
            other.IsConnected.Should().BeTrue();

            PasswordChangeOutcome outcome = await alice.Client.ChangePasswordAsync("password123", "password456", rememberedUsername: null)
                .ConfigureAwait(true);

            outcome.Code.Should().Be(PasswordChangeCode.Ok);
            await live.UntilAsync(() => !other.IsConnected, "the other device is disconnected").ConfigureAwait(true);
            alice.Client.IsConnected.Should().BeTrue();
            live.ShouldHaveSent(typeof(PasswordChangeRequest));
        }
    }
}
