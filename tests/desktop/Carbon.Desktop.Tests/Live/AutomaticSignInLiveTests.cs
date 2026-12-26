// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Session;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>The sign-in a client makes by itself: with no account, with one that has a hero and with one that has none.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class AutomaticSignInLiveTests
{
    [Fact]
    public async Task ItRegistersOrSignsIn_MakesAHeroWhenThereIsNone_AndEnters()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            (Guid first, string firstName) = await EnterAsync(live, "nobody", "rowan").ConfigureAwait(true);
            firstName.Should().Be("rowan", "there was no account and no hero, so both are made");

            (Guid again, string againName) = await EnterAsync(live, "nobody", "marlow").ConfigureAwait(true);
            again.Should().Be(first, "the account and its hero are there");
            againName.Should().Be("rowan");

            MultiplayerSession registering = NewClient(live, "empty", "hollis");
            await using (registering.ConfigureAwait(true))
            {
                (await registering.RegisterAsync("127.0.0.1", live.Server.TcpPort, "empty", "password123").ConfigureAwait(true))
                    .Succeeded.Should().BeTrue();
            }

            (_, string madeName) = await EnterAsync(live, "empty", "bracken").ConfigureAwait(true);
            madeName.Should().Be("bracken", "the account was there with no hero");
        }
    }

    private static MultiplayerSession NewClient(LiveWorld live, string account, string hero) => new(
        new ServerOptions
        {
            ServerHost = "127.0.0.1",
            ServerTcpPort = live.Server.TcpPort,
            Username = account,
            Password = "password123",
            CharacterName = hero,
        },
        new PathOptions(),
        new ManualClock());

    private static async Task<(Guid Id, string Name)> EnterAsync(LiveWorld live, string account, string hero)
    {
        MultiplayerSession client = NewClient(live, account, hero);
        await using (client.ConfigureAwait(true))
        {
            await Eventually.CompletesAsync(client.InitializeAsync(), "the sign-in ends in a world").ConfigureAwait(true);
            IReadOnlyList<CharacterRosterEntry> roster = await client.ListCharactersAsync().ConfigureAwait(true);
            roster.Should().ContainSingle();
            client.ActiveCharacterId.Should().Be(roster[0].CharacterId);
            return (client.ActiveCharacterId, client.ActiveCharacterName);
        }
    }
}
