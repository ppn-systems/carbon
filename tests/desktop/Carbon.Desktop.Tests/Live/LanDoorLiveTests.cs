// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Chat;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Connection;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Singleplayer.Lan;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Notices;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Nalix.SDK.Transport.Extensions;
using Xunit;
using Carbon.Desktop.LocalWorlds;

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

    // Two tiles off, for a body reaches over the tile beside it and nothing is built under a body.
    private static readonly (int X, int Y)[] s_westBedOffsets = [(-2, 0), (-2, 1), (-2, -1)];
    private static readonly (int X, int Y)[] s_eastBedOffsets = [(2, 0), (2, 1), (2, -1)];

    private readonly string _directory = Directory.CreateTempSubdirectory("carbon-lan-").FullName;
    private readonly List<LiveHeroClient> _clients = [];

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task OpenWorld_AGuestJoinsTradesAndIsSentHome_AndIsThereTheNextTime()
    {
        ushort port = LiveServer.FreeTcpPort();
        ProcessLocalWorld world = new(TestMachine.Paths());
        await using (world.ConfigureAwait(true))
        {
            this.Start(world, port);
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
                ChatLine refusal = await this.AnswerAsync(guest, "/give wood_log 3").ConfigureAwait(true);
                refusal.CommandFeedbackCode.Should().Be(CommandFeedbackCode.PermissionDenied, "cheats are the owner's");
                await this.CommandAsync(owner, "/give wood_log 3", () => Holds(owner), "the owner is given the item").ConfigureAwait(true);
                guest.Count(FirstHeld(owner)).Should().Be(0, "the refused command gave the guest nothing");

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

    [Fact]
    public async Task OpenWorld_BothLieDown_AndBothSeeTheMorning()
    {
        ushort port = LiveServer.FreeTcpPort();
        ProcessLocalWorld world = new(TestMachine.Paths());
        await using (world.ConfigureAwait(true))
        {
            this.Start(world, port);
            LiveHeroClient owner = this.NewClient("owner", port);
            LiveHeroClient guest = this.NewClient("friend", port);
            await using (owner.ConfigureAwait(true))
            await using (guest.ConfigureAwait(true))
            {
                await this.SignInOwnerAsync(owner, port).ConfigureAwait(true);
                _ = await EnterAsync(owner, await CreateHeroAsync(owner).ConfigureAwait(true)).ConfigureAwait(true);
                world.TrySetLanOpen(true).Should().BeTrue();
                await this.UntilAsync(() => world.Lan.State == LanDoorState.Open, "the host answers that it is open").ConfigureAwait(true);
                (await RegisterAsync(guest, port).ConfigureAwait(true)).Succeeded.Should().BeTrue();
                _ = await EnterAsync(guest, await CreateHeroAsync(guest).ConfigureAwait(true)).ConfigureAwait(true);
                world.TrySetCheatsEnabled(true).Should().BeTrue();
                await this.UntilAsync(() => owner.Client.Chat.AvailableCommands.Any(c => c.Name == "tp"), "the owner may command").ConfigureAwait(true);

                // Creative builds for nothing.
                await this.CommandAsync(owner, "/gamemode creative", () => IsCreative(owner), "the owner is creative").ConfigureAwait(true);
                await this.GoToOpenGroundAsync(owner).ConfigureAwait(true);
                ((int X, int Y) west, (int X, int Y) east) = await this.PlaceTwoBedsAsync(owner).ConfigureAwait(true);
                await this.BringToTheBedsAsync(owner, guest, west, east).ConfigureAwait(true);
                await this.CommandAsync(owner, "/time set 22", () => owner.Client.Sky.TimeHour is >= 22f, "night falls").ConfigureAwait(true);

                owner.Client.Growth.TryToggleRest().Should().BeTrue();
                guest.Client.Growth.TryToggleRest().Should().BeTrue();

                await this.UntilAsync(
                    () => owner.Client.Pose.Sleep.Night.State == NightSleepState.Morning &&
                        guest.Client.Pose.Sleep.Night.State == NightSleepState.Morning,
                    "both see the morning").ConfigureAwait(true);
                await this.UntilAsync(
                    () => guest.Client.Sky.TimeHour is >= 6f and < 8f, "it is morning for the guest").ConfigureAwait(true);
            }
        }
    }

    private static (int X, int Y) Tile(LiveHeroClient client) =>
        ((int)MathF.Floor(client.Position.X / 32f), (int)MathF.Floor(client.Position.Y / 32f));

    private async Task CommandAsync(LiveHeroClient client, string command, Func<bool> done, string what)
    {
        ChatLine answer = await this.AnswerAsync(client, command).ConfigureAwait(true);
        answer.IsCommandError.Should().BeFalse("{0} was answered {1}", command, answer.CommandFeedbackCode);
        await this.UntilAsync(done, what).ConfigureAwait(true);
    }

    // The server runs one order of a connection at a time and refuses the next (ADR-137), and what an order did can show
    // before the order has ended. Only its answer says that the next one will be taken.
    private async Task<ChatLine> AnswerAsync(LiveHeroClient client, string command)
    {
        // A long command says first that it started, and answers later (ADR-137 D3).
        IEnumerable<ChatLine> answers = client.Lines.Where(
            l => l.CommandFeedbackCode is not CommandFeedbackCode.None and not CommandFeedbackCode.CommandStarted);
        int before = answers.Count();
        await this.ReadyAsync(client).ConfigureAwait(true);
        client.Client.Chat.TrySendCommand(command).Should().BeTrue();
        await this.UntilAsync(() => answers.Count() > before, $"{command} is answered").ConfigureAwait(true);
        return answers.ElementAt(before);
    }

    // A bed each, for one bed holds one sleeper (ADR-206 D3).
    private async Task<((int X, int Y) West, (int X, int Y) East)> PlaceTwoBedsAsync(LiveHeroClient builder)
    {
        (int x, int y) = Tile(builder);
        await this.LayFloorAsync(builder, x, y).ConfigureAwait(true);
        (int X, int Y) west = await this.PlaceABedAsync(builder, x, y, s_westBedOffsets).ConfigureAwait(true);
        return (west, await this.PlaceABedAsync(builder, x, y, s_eastBedOffsets).ConfigureAwait(true));
    }

    // A loaded machine can lose a link, and a client that is taking it up again sends nothing: a player waits for it.
    private Task ReadyAsync(LiveHeroClient client) => this.UntilAsync(
        () => client.Client.IsReady && client.Client.LinkState == SessionLinkState.Online, $"{client.Name} is online");

    // Until the bed shows or the server refuses the site: how long that takes says nothing.
    private async Task<(int X, int Y)> PlaceABedAsync(LiveHeroClient builder, int x, int y, (int X, int Y)[] offsets)
    {
        await this.ReadyAsync(builder).ConfigureAwait(true);
        ConcurrentQueue<OpStatus> refusals = new();
        using IDisposable replies = builder.Client.Connection.Tcp!.On<MutationResult>(reply =>
        {
            if (reply.RequestOpCode == MapOpCode.PlaceStructure && reply.Status != OpStatus.Ok)
            {
                refusals.Enqueue(reply.Status);
            }
        });
        foreach ((int dx, int dy) in offsets)
        {
            (int X, int Y) site = (x + dx, y + dy);
            int refused = refusals.Count;
            builder.Client.Building.TryPlaceStructure(site.X, site.Y, StructureKind.WoodBed).Should().BeTrue();
            await this.UntilAsync(
                () => Stands(builder, site, StructureKind.WoodBed) || refusals.Count > refused, "the server places the bed or refuses it")
                .ConfigureAwait(true);
            if (Stands(builder, site, StructureKind.WoodBed))
            {
                return site;
            }
        }

        Assert.Fail("the ground here takes no bed: " + string.Join(", ", refusals));
        return default;
    }

    // A bed stands only on a floor. One drag, for single pieces are rate limited.
    private async Task LayFloorAsync(LiveHeroClient builder, int x, int y)
    {
        (int X, int Y)[] tiles = [.. from dy in Enumerable.Range(-2, 5) from dx in Enumerable.Range(-2, 5) select (x + dx, y + dy)];
        builder.Client.Building.TryPlaceStructureBatch(tiles, StructureKind.WoodFloor).Should().BeTrue();
        await this.UntilAsync(() => tiles.Count(tile => Stands(builder, tile, StructureKind.WoodFloor)) >= 20, "the floor is laid").ConfigureAwait(true);
    }

    private static bool IsCreative(LiveHeroClient client) => (client.Client.LocalCharacterTraits & CharacterTraits.CreativeMode) != 0;

    private static bool Stands(LiveHeroClient client, (int X, int Y) site, StructureKind kind) =>
        client.Client.TryGetChunkWorld()?.Buildings.TryGetStructure(site.X, site.Y, out StructureTile standing) == true &&
        standing.Type == kind;

    // Away from the arrival ground, where nothing is built while the door is open.
    private async Task GoToOpenGroundAsync(LiveHeroClient owner)
    {
        await this.CommandAsync(owner, "/tp owner overworld", () => owner.Client.WorldId == LiveWorld.Overworld, "the owner stands in the overworld")
            .ConfigureAwait(true);
        await this.CommandAsync(owner, "/tp 2 33", () => Tile(owner) == (2, 33), "the owner steps away").ConfigureAwait(true);
    }

    // Each on the inner side of their bed, in its reach and apart: two heroes on one spot push each other, and a
    // sleeper who is moved gets up.
    private async Task BringToTheBedsAsync(LiveHeroClient owner, LiveHeroClient guest, (int X, int Y) west, (int X, int Y) east)
    {
        await this.CommandAsync(owner, "/tp friend overworld", () => guest.Client.WorldId == LiveWorld.Overworld, "the friend stands in the overworld")
            .ConfigureAwait(true);
        // Only here: a guest enters a world in that world's mode. No monster's blow gets the friend up from a creative bed.
        await this.CommandAsync(owner, "/gamemode creative friend", () => IsCreative(guest), "the friend is creative").ConfigureAwait(true);
        (int X, int Y) left = (west.X + 1, west.Y);
        (int X, int Y) right = (east.X - 1, east.Y);
        await this.CommandAsync(owner, $"/tp {left.X} {left.Y}", () => Tile(owner) == left, "the owner stands by the west bed").ConfigureAwait(true);
        await this.CommandAsync(owner, $"/tp friend {right.X} {right.Y}", () => Tile(guest) == right, "the friend stands by the east one").ConfigureAwait(true);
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

    private void Start(ProcessLocalWorld world, ushort port)
    {
        Process host = RealLocalHost.Start(_directory, port, Secret, "--singleplayer");
        world.Listen(world.Adopt(host, _directory), port);
    }

    private LiveHeroClient NewClient(string name, ushort port)
    {
        LiveHeroClient client = new(name, NewSession(port));
        _clients.Add(client);
        return client;
    }

    private static MultiplayerSession NewSession(ushort port) =>
        new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port }, TestMachine.Paths());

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
