// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Items.Catalog;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// A local world opened to a friend (ADR-203): the real host process and two real clients open it, join, form a party,
/// trade and close it; the guest reads why, and what it did is saved.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class LanDoorLiveTests : IDisposable
{
    private const string Secret = "lan-test-secret-0123456789abcdef";
    private const string Password = "password123";

    private readonly string _directory = Directory.CreateTempSubdirectory("carbon-lan-").FullName;
    private readonly List<LiveHeroClient> _clients = [];

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task OpenWorld_AGuestJoinsTradesAndIsSentHome_AndIsThereTheNextTime()
    {
        ushort port = LiveServer.FreeTcpPort();
        LocalWorld world = new(new PathOptions());
        await using (world.ConfigureAwait(true))
        {
            using Process host = this.Start(world, port);
            LiveHeroClient owner = this.NewClient("owner", port);
            LiveHeroClient guest = this.NewClient("friend", port);
            await using (owner.ConfigureAwait(true))
            await using (guest.ConfigureAwait(true))
            {
                await this.SignInOwnerAsync(owner, port).ConfigureAwait(true);
                _ = await EnterAsync(owner, await CreateHeroAsync(owner).ConfigureAwait(true)).ConfigureAwait(true);
                (await RegisterAsync(guest, port).ConfigureAwait(true)).Succeeded.Should().BeFalse("the door is shut");

                world.TrySetLanOpen(true).Should().BeTrue();
                await this.UntilAsync(() => world.Lan.State == LanDoorState.Open, "the host answers that it is open").ConfigureAwait(true);
                (await RegisterAsync(guest, port).ConfigureAwait(true)).Succeeded.Should().BeTrue();
                Guid hero = await CreateHeroAsync(guest).ConfigureAwait(true);
                _ = await EnterAsync(guest, hero).ConfigureAwait(true);
                await this.UntilAsync(() => world.Lan.Guests.SequenceEqual(["friend"]), "the owner sees who is in").ConfigureAwait(true);
                await this.UntilAsync(() => owner.See(guest) is not null && guest.See(owner) is not null, "the two see each other").ConfigureAwait(true);

                // Cheats are the owner's alone: the guest asks for the same and gets nothing (D4).
                world.TrySetCheatsEnabled(true).Should().BeTrue();
                await this.UntilAsync(() => owner.Client.Chat.AvailableCommands.Any(c => c.Name == "give"), "the owner may give").ConfigureAwait(true);
                guest.Client.Chat.AvailableCommands.Should().NotContain(c => c.Name == "give");
                guest.Client.Chat.TrySendCommand("/give wood_log 3").Should().BeTrue();
                owner.Client.Chat.TrySendCommand("/give wood_log 3").Should().BeTrue();
                await this.UntilAsync(() => Holds(owner), "the owner is given the item").ConfigureAwait(true);

                await this.FormAPartyAsync(owner, guest).ConfigureAwait(true);
                await this.GiveOverATradeAsync(owner, guest).ConfigureAwait(true);
                uint gift = FirstHeld(owner);
                int held = guest.Count(gift);

                world.TrySetLanOpen(false).Should().BeTrue();
                await this.UntilAsync(
                    () => guest.Client.LinkState == SessionLinkState.HostClosedWorld && world.Lan.State == LanDoorState.Closed &&
                        guest.Lines.Any(l => l.NoticeKind == SystemNoticeKind.HostClosedWorld),
                    "the guest is told and the door is shut").ConfigureAwait(true);
                (await SignInAsync(guest, port).ConfigureAwait(true)).Succeeded.Should().BeFalse("the door is shut again");

                world.TrySetLanOpen(true).Should().BeTrue();
                await this.UntilAsync(() => world.Lan.State == LanDoorState.Open, "it opens anew").ConfigureAwait(true);
                (await SignInAsync(guest, port).ConfigureAwait(true)).Succeeded.Should().BeTrue();
                (await guest.Client.ListCharactersAsync().ConfigureAwait(true)).Select(c => c.CharacterId).Should().Equal(hero);
                _ = await EnterAsync(guest, hero).ConfigureAwait(true);
                await this.UntilAsync(() => guest.Count(gift) == held, "what was traded is in the guest's bag").ConfigureAwait(true);

                world.TrySendOut("friend").Should().BeTrue();
                await this.UntilAsync(() => guest.Client.LinkState == SessionLinkState.SentOutByHost, "the guest is sent out").ConfigureAwait(true);
                (await SignInAsync(guest, port).ConfigureAwait(true)).Succeeded.Should().BeFalse("it stays out until the door is opened anew");
                owner.Client.LinkState.Should().Be(SessionLinkState.Online);
            }
        }
    }

    private static Task<AuthenticationOutcome> RegisterAsync(LiveHeroClient guest, ushort port) =>
        guest.Client.RegisterAsync("127.0.0.1", port, guest.Name, Password);

    private static Task<AuthenticationOutcome> SignInAsync(LiveHeroClient guest, ushort port) =>
        guest.Client.LoginAsync("127.0.0.1", port, guest.Name, Password);

    private static async Task<Guid> CreateHeroAsync(LiveHeroClient client)
    {
        _ = await client.Client.CreateCharacterAsync(client.Name, new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true);
        return (await client.Client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;
    }

    private static async Task<bool> EnterAsync(LiveHeroClient client, Guid hero)
    {
        (bool entered, string message) = await client.Client.EnterWorldAsync(hero).ConfigureAwait(true);
        entered.Should().BeTrue(message);
        return entered;
    }

    private static bool Holds(LiveHeroClient client) =>
        Enumerable.Range(0, PlayerInventoryLayout.TotalCapacity).Any(i => client.Client.GetInventorySlot(i).ItemId != 0);

    private static uint FirstHeld(LiveHeroClient client) =>
        Enumerable.Range(0, PlayerInventoryLayout.TotalCapacity).Select(i => client.Client.GetInventorySlot(i).ItemId).First(id => id != 0);

    private async Task FormAPartyAsync(LiveHeroClient owner, LiveHeroClient guest)
    {
        owner.Client.Parties.TryInvite(guest.Name).Should().BeTrue();
        await this.UntilAsync(() => guest.Lines.Any(l => l.HasOpenOffer), "the guest is invited").ConfigureAwait(true);
        guest.Client.Chat.TryAnswer(guest.Lines.First(l => l.HasOpenOffer).NoticeId, accept: true).Should().BeTrue();
        await this.UntilAsync(
            () => owner.Client.Parties.Current?.Members.Count == 2 && guest.Client.Parties.Current?.Members.Count == 2,
            "both see the party").ConfigureAwait(true);
    }

    // The owner gives the guest one of what it was given.
    private async Task GiveOverATradeAsync(LiveHeroClient owner, LiveHeroClient guest)
    {
        uint gift = FirstHeld(owner);
        ushort slot = owner.SlotOf(gift);
        int had = guest.Count(gift);
        had.Should().Be(0, "the guest's own command gave it nothing");
        owner.Client.PlayerTrade.TryRequest(owner.See(guest)!.Value.NetworkId).Should().BeTrue();
        await this.UntilAsync(() => guest.Client.PlayerTrade.Invites.Count == 1, "the guest is asked").ConfigureAwait(true);
        guest.Client.PlayerTrade.TryRespond(guest.See(owner)!.Value.NetworkId, accept: true).Should().BeTrue();
        await this.UntilAsync(
            () => owner.Client.PlayerTrade.Active is { IsWindowOpen: true } && guest.Client.PlayerTrade.Active is { IsWindowOpen: true },
            "both windows open").ConfigureAwait(true);
        owner.Client.PlayerTrade.TrySetOffer(owner.Client.PlayerTrade.Active!, 0, [new(slot, new(gift, 1))]).Should().BeTrue();
        await this.UntilAsync(() => guest.Client.PlayerTrade.Active is { TheirLines.Count: 1 }, "the guest sees the offer").ConfigureAwait(true);
        owner.Client.PlayerTrade.TryLock(owner.Client.PlayerTrade.Active!).Should().BeTrue();
        guest.Client.PlayerTrade.TryLock(guest.Client.PlayerTrade.Active!).Should().BeTrue();
        await this.UntilAsync(
            () => owner.Client.PlayerTrade.Active?.CanConfirm(DateTimeOffset.UtcNow) == true &&
                guest.Client.PlayerTrade.Active?.CanConfirm(DateTimeOffset.UtcNow) == true,
            "both may confirm").ConfigureAwait(true);
        owner.Client.PlayerTrade.TryConfirm(owner.Client.PlayerTrade.Active!).Should().BeTrue();
        guest.Client.PlayerTrade.TryConfirm(guest.Client.PlayerTrade.Active!).Should().BeTrue();
        await this.UntilAsync(() => guest.Count(gift) == had + 1, "the gift arrives").ConfigureAwait(true);
    }

    private Process Start(LocalWorld world, ushort port)
    {
        Process host = RealLocalHost.Start(_directory, port, Secret, "--singleplayer");
        world.Listen(world.Adopt(host, _directory), port);
        return host;
    }

    private LiveHeroClient NewClient(string name, ushort port)
    {
        LiveHeroClient client = new(name, NewSession(port));
        _clients.Add(client);
        return client;
    }

    private static MultiplayerSession NewSession(ushort port) =>
        new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port }, new PathOptions());

    private async Task SignInOwnerAsync(LiveHeroClient owner, ushort port)
    {
        bool signedIn = false;
        async Task TryToSignInAsync() =>
            signedIn = (await owner.Client.LoginAsync("127.0.0.1", port, "local", Secret).ConfigureAwait(true)).Succeeded;
        await Eventually.UntilAsync(() => signedIn, "the local host listens", TryToSignInAsync, pauseMilliseconds: 200).ConfigureAwait(true);
    }

    // Frames of both clients, until it holds.
    private async Task UntilAsync(Func<bool> until, string what) => await Eventually.UntilAsync(until, what, () =>
    {
        foreach (LiveHeroClient client in _clients)
        {
            client.Client.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
            client.Drain();
        }
    }, pauseMilliseconds: 33).ConfigureAwait(true);
}
