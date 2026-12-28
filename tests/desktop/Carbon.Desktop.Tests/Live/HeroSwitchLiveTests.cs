// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Items.Catalog;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// Changing over between the owner's heroes (ADR-204 D3): the real host process stays up while one client leaves a hero
/// and enters another, twice, and each hero keeps what is its own.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class HeroSwitchLiveTests : IDisposable
{
    private const string Secret = "heroes-test-secret-0123456789abc";

    private static readonly CharacterLook s_first = new(1, 0, [0, 0, 0, 0]);
    private static readonly CharacterLook s_second = new(1, 0, [1, 2, 0, 1]);

    private readonly string _directory = Directory.CreateTempSubdirectory("carbon-heroes-").FullName;
    private readonly ItemCatalog _items = ItemRules.LoadShippedDefaults().ItemCatalog;
    private readonly List<LiveHeroClient> _clients = [];

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task ChangingOverTwice_KeepsEachHerosBagPlaceLookAndQuests()
    {
        ushort port = LiveServer.FreeTcpPort();
        LocalWorld world = new(new PathOptions());
        await using (world.ConfigureAwait(true))
        {
            using Process host = RealLocalHost.Start(_directory, port, Secret, "--singleplayer");
            world.Listen(world.Adopt(host, _directory), port);
            LiveHeroClient owner = this.NewClient("owner", port);
            await using (owner.ConfigureAwait(true))
            {
                await this.SignInAsync(owner, port).ConfigureAwait(true);
                uint log = _items.ResolveId("wood_log");
                uint stone = _items.ResolveId("stone_chunk");

                // The first hero is named last in the alphabet, so that the order by name would be the wrong one.
                Guid zed = await CreateAsync(owner, "zed", s_first).ConfigureAwait(true);
                await this.EnterAsync(owner, zed, s_first).ConfigureAwait(true);
                world.TrySetCheatsEnabled(true).Should().BeTrue();
                await this.UntilAsync(() => owner.Client.Chat.AvailableCommands.Any(c => c.Name == "give"), "the owner may give").ConfigureAwait(true);
                await this.GiveAsync(owner, "wood_log", 3, log).ConfigureAwait(true);
                (int x, int y) = Tile(owner);
                (int X, int Y) place = (x + 3, y);
                await this.CommandAsync(owner, $"/tp {place.X} {place.Y}", () => Tile(owner) == place, "zed walks off").ConfigureAwait(true);
                await this.UntilAsync(() => owner.Client.Quests.View.Accepted, "zed begins the chain").ConfigureAwait(true);
                await this.UntilAsync(() => owner.Client.Quests.View.Progress == 3, "the logs count towards the quest").ConfigureAwait(true);

                await LeaveAsync(owner).ConfigureAwait(true);
                Guid aaron = await CreateAsync(owner, "aaron", s_second).ConfigureAwait(true);
                await this.EnterAsync(owner, aaron, s_first).ConfigureAwait(true);
                owner.Client.LocalPlayerLook.Should().Be(s_second, "the look is the hero's, not the one the client holds");
                owner.Count(log).Should().Be(0);
                await this.UntilAsync(() => owner.Client.Quests.View.Accepted, "aaron begins the chain").ConfigureAwait(true);
                owner.Client.Quests.View.Progress.Should().Be(0, "the chain is the hero's own");
                await this.GiveAsync(owner, "stone_chunk", 2, stone).ConfigureAwait(true);

                await LeaveAsync(owner).ConfigureAwait(true);
                (await NamesAsync(owner).ConfigureAwait(true)).Should().Equal("aaron", "zed");
                await this.EnterAsync(owner, zed, s_second).ConfigureAwait(true);
                owner.Client.LocalPlayerLook.Should().Be(s_first);
                owner.Count(log).Should().Be(3);
                owner.Count(stone).Should().Be(0);
                Tile(owner).Should().Be(place);
                await this.UntilAsync(() => owner.Client.Quests.View.Progress == 3, "zed is where zed was in the chain").ConfigureAwait(true);

                await LeaveAsync(owner).ConfigureAwait(true);
                (await NamesAsync(owner).ConfigureAwait(true)).Should().Equal("zed", "aaron");
                await this.EnterAsync(owner, aaron, s_first).ConfigureAwait(true);
                owner.Count(stone).Should().Be(2);
                owner.Count(log).Should().Be(0);
                host.HasExited.Should().BeFalse("the world never stopped");
            }
        }
    }

    [Fact]
    public async Task LeavingAHero_OverTheWire_IsRefusedWhileAnotherPlayerIsThere()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed()).ConfigureAwait(true);
            live.Worlds.Worlds[0].Shared.Household.Join(alice.Client.ActiveCharacterId);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed()).ConfigureAwait(true);

            (await alice.Client.LeaveHeroAsync().ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);
            (await bob.Client.LeaveHeroAsync().ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);

            live.ShouldHaveSent(typeof(LeaveHero));
        }
    }

    private LiveHeroClient NewClient(string name, ushort port)
    {
        LiveHeroClient client = new(name, NewSession(port));
        _clients.Add(client);
        return client;
    }

    private static MultiplayerSession NewSession(ushort port) =>
        new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port }, new PathOptions());

    private static (int X, int Y) Tile(LiveHeroClient client) =>
        ((int)MathF.Floor(client.Position.X / 32f), (int)MathF.Floor(client.Position.Y / 32f));

    private static async Task<Guid> CreateAsync(LiveHeroClient owner, string name, CharacterLook look)
    {
        CharacterCreationOutcome created = await owner.Client.CreateCharacterAsync(name, look).ConfigureAwait(true);
        created.Succeeded.Should().BeTrue(created.Status.ToString());
        IReadOnlyList<CharacterRosterEntry> heroes = await owner.Client.ListCharactersAsync().ConfigureAwait(true);
        return heroes.Single(h => h.Name == name).CharacterId;
    }

    private static async Task<IReadOnlyList<string>> NamesAsync(LiveHeroClient owner) =>
        [.. (await owner.Client.ListCharactersAsync().ConfigureAwait(true)).Select(h => h.Name)];

    private static async Task LeaveAsync(LiveHeroClient owner) =>
        (await owner.Client.LeaveHeroAsync().ConfigureAwait(true)).Should().Be(OpStatus.Ok);

    private async Task EnterAsync(LiveHeroClient owner, Guid hero, CharacterLook profile)
    {
        (bool entered, string message) = await owner.Client.EnterWorldAsync(hero, profile).ConfigureAwait(true);
        entered.Should().BeTrue(message);
        await this.UntilAsync(() => owner.Client.IsReady && owner.Client.TryGetChunkWorld() is not null, "the hero is in the world").ConfigureAwait(true);
    }

    private async Task GiveAsync(LiveHeroClient owner, string code, int quantity, uint id) =>
        await this.CommandAsync(owner, $"/give {code} {quantity}", () => owner.Count(id) == quantity, $"{code} is given").ConfigureAwait(true);

    private async Task CommandAsync(LiveHeroClient owner, string command, Func<bool> done, string what)
    {
        owner.Client.Chat.TrySendCommand(command).Should().BeTrue();
        await this.UntilAsync(done, what).ConfigureAwait(true);
    }

    private async Task SignInAsync(LiveHeroClient owner, ushort port)
    {
        bool signedIn = false;
        async Task TryToSignInAsync() =>
            signedIn = (await owner.Client.LoginAsync("127.0.0.1", port, "local", Secret).ConfigureAwait(true)).Succeeded;
        await Eventually.UntilAsync(() => signedIn, "the local host listens", TryToSignInAsync, pauseMilliseconds: 200).ConfigureAwait(true);
    }

    private async Task UntilAsync(Func<bool> until, string what) => await Eventually.UntilAsync(until, what, () =>
    {
        foreach (LiveHeroClient client in _clients)
        {
            client.Client.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
            client.Drain();
        }
    }, pauseMilliseconds: 33).ConfigureAwait(true);
}
