// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Application.Identity;
using Carbon.Application.Permissions;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Host.Tests.Fakes;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Security;
using FluentAssertions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Who may sign in to a local world, against the real handlers and account services (ADR-203 D2 to D4): every kind of
/// address with the door shut, open and shut again; a guest only while it is open; the owner only from the machine itself with the launch secret.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class LanDoorSignInTests
{
    private const string Secret = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";
    private const string Password = "a-long-password";

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("::1", true)]
    [InlineData("10.0.0.7", true)]
    [InlineData("172.16.4.1", true)]
    [InlineData("192.168.1.20", true)]
    [InlineData("169.254.3.3", true)]
    [InlineData("100.64.1.2", true)]
    [InlineData("26.1.2.3", true)]
    [InlineData("25.1.2.3", true)]
    [InlineData("::ffff:192.168.1.20", true)]
    [InlineData("fd00::7", true)]
    [InlineData("fe80::7%2", true)]
    [InlineData("2620:9b::1901:1", true)]
    [InlineData("198.51.100.4", false)]
    [InlineData("::ffff:198.51.100.4", false)]
    [InlineData("2001:db8::1", false)]
    [InlineData("100.128.0.1", false)]
    [InlineData("172.32.0.1", false)]
    [InlineData("10.1", false)]
    [InlineData("not-an-address", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public Task SignIn_ByAddress_WithTheDoorShutOpenAndShutAgain(string? address, bool whileOpen) =>
        RunAsync(async world =>
        {
            (await world.RegisterAsync("guest", address).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials, "a shut world takes no account, from any address");

            world.Seats.Open();
            (await world.RegisterAsync("another", address).ConfigureAwait(true)).Status
                .Should().Be(whileOpen ? AuthStatus.Ok : AuthStatus.InvalidCredentials);

            _ = world.Seats.Shut();
            (await world.SignInAsync("another", Password, address).ConfigureAwait(true)).Status
                .Should().Be(AuthStatus.InvalidCredentials, "a shut world has no guest");
        });

    [Theory]
    [InlineData("127.0.0.1", Secret, AuthStatus.Ok)]
    [InlineData("127.0.0.1", "wrong-secret", AuthStatus.InvalidCredentials)]
    [InlineData("192.168.1.20", Secret, AuthStatus.InvalidCredentials)]
    [InlineData("100.64.1.2", Secret, AuthStatus.InvalidCredentials)]
    public Task SignIn_AsTheOwner_TakesTheMachineItselfAndTheSecret(string address, string secret, AuthStatus answer) =>
        RunAsync(async world =>
        {
            world.Seats.Open();

            (await world.SignInAsync("local", secret, address).ConfigureAwait(true)).Status.Should().Be(answer);
        });

    [Theory]
    [InlineData("local")]
    [InlineData("LOCAL")]
    public Task Register_AsTheOwner_IsRefusedToAGuest(string name) =>
        RunAsync(async world =>
        {
            world.Seats.Open();

            (await world.RegisterAsync(name, "192.168.1.20").ConfigureAwait(true)).Status.Should().NotBe(AuthStatus.Ok);
        });

    [Fact]
    public Task SignIn_OfAGuestWithCheatsOn_HasTheOrdinaryRole() =>
        RunAsync(async world =>
        {
            world.Seats.Open();

            Seen guest = await world.RegisterAsync("guest", "192.168.1.20").ConfigureAwait(true);
            Seen owner = await world.SignInAsync("local", Secret, "127.0.0.1").ConfigureAwait(true);

            guest.Connection.Level.Should().Be(PermissionLevel.USER);
            world.Roles.ResolveConnectionRole(guest.ConnectionId).Id.Should().Be("player");
            world.Roles.ResolveConnectionRole(owner.ConnectionId).Id.Should().Be("owner");
            world.Roles.IsOwner(guest.ConnectionId).Should().BeFalse();
            ((int)owner.Connection.Level).Should().BeGreaterThan((int)PermissionLevel.USER);
        });

    [Fact]
    public Task SignIn_OfTheOwnerAgain_WhileTheWorldIsOpenAndFull_IsAdmitted() =>
        RunAsync(async world =>
        {
            world.Seats.Open();
            for (int i = 1; i < GuestSeats.MaxPlayers; i++)
            {
                (await world.RegisterAsync($"guest{i}", $"192.168.1.{i}").ConfigureAwait(true)).Status.Should().Be(AuthStatus.Ok);
            }

            (await world.RegisterAsync("late", "192.168.1.90").ConfigureAwait(true)).Status.Should().Be(AuthStatus.WorldFull);
            (await world.SignInAsync("local", Secret, "127.0.0.1").ConfigureAwait(true)).Status.Should().Be(AuthStatus.Ok);
            world.Seats.Names().Should().HaveCount(GuestSeats.MaxPlayers - 1).And.NotContain("local");
        });

    [Fact]
    public Task SendOut_KeepsTheGuestOutUntilTheDoorIsOpenedAnew() =>
        RunAsync(async world =>
        {
            world.Seats.Open();
            (await world.RegisterAsync("guest", "192.168.1.20").ConfigureAwait(true)).Status.Should().Be(AuthStatus.Ok);

            world.Seats.SendOut("GUEST").Should().NotBeNull();

            (await world.SignInAsync("guest", Password, "192.168.1.20").ConfigureAwait(true)).Status.Should().NotBe(AuthStatus.Ok);
            (await world.SignInAsync("guest", Password, "192.168.1.21").ConfigureAwait(true)).Status.Should().Be(AuthStatus.Locked);

            _ = world.Seats.Shut();
            world.Seats.Open();
            (await world.SignInAsync("guest", Password, "192.168.1.20").ConfigureAwait(true)).Status.Should().Be(AuthStatus.Ok);
        });

    [Fact]
    public Task SignIn_WhoseLineClosesDuringTheHash_KeepsNoSeatAndNoRole() =>
        RunAsync(async world =>
        {
            world.Seats.Open();
            world.Hasher.ClosesTheLine = true;

            Seen gone = await world.RegisterAsync("guest", "192.168.1.20", answered: false).ConfigureAwait(true);

            world.Seats.Names().Should().BeEmpty();
            world.Roles.TryGetCaller(gone.ConnectionId, "guest", out _).Should().BeFalse();
        });

    private static async Task RunAsync(Func<LocalWorld, Task> test)
    {
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            using LocalWorld world = new();
            await test(world).ConfigureAwait(true);
        }
        finally
        {
            PacketRegistry.Configure(null);
        }
    }

    private sealed record Seen(AuthStatus Status, ulong ConnectionId, IConnection Connection);

    private sealed class LocalWorld : IDisposable
    {
        private readonly TestAccounts _accounts;
        private readonly TestIdentityHandlers _handlers;
        private readonly ISessionTransportRegistry _transports = Substitute.For<ISessionTransportRegistry>();
        private ulong _connections;

        public LocalWorld()
        {
            WorldDoor door = new(localWorld: true);
            this.Seats = new GuestSeats(door);
            this.Roles = new ConnectionRoleTracker(
                new RoleCommandAuthorization(RoleCatalog.CreateDefault()), singleplayerAllowCheats: true, door: door);
            this.Hasher = new LineClosingHasher(() => _transports.IsStreamClosed(Arg.Any<ulong>()).Returns(true));
            _accounts = new TestAccounts(new InMemoryAccountStore(), hasher: this.Hasher, door: door, secret: Secret);
            _handlers = new TestIdentityHandlers(
                _accounts.Services,
                Substitute.For<IWorldSessionGateway>(),
                _transports,
                GameConfigStore.CreateEmpty(),
                static () => null,
                door: door,
                seats: this.Seats,
                roles: this.Roles);
        }

        public GuestSeats Seats { get; }

        public LineClosingHasher Hasher { get; }

        public ConnectionRoleTracker Roles { get; }

        public Task<Seen> RegisterAsync(string name, string? address, bool answered = true) =>
            this.AskAsync<RegisterAccount>(
                p => (p.Username, p.Password, p.ClientProtocolVersion) = (name, Password, WireProtocol.Version),
                address,
                _handlers.SignIn.HandleRegisterAccountAsync,
                answered);

        public Task<Seen> SignInAsync(string name, string password, string? address) =>
            this.AskAsync<SignIn>(
                p => (p.Username, p.Password, p.ClientProtocolVersion) = (name, password, WireProtocol.Version),
                address,
                _handlers.SignIn.HandleSignInAsync);

        public void Dispose() => _accounts.Dispose();

        private async Task<Seen> AskAsync<TPacket>(Action<TPacket> fill, string? address, Func<IPacketContext<TPacket>, ValueTask> handle, bool answered = true)
            where TPacket : IPacket, IDisposable, new()
        {
            using TPacket packet = new();
            fill(packet);
            ulong connectionId = ++_connections;
            INetworkEndpoint endpoint = Substitute.For<INetworkEndpoint>();
            endpoint.Address.Returns(address);
            IConnection connection = Substitute.For<IConnection>();
            connection.NetworkEndpoint.Returns(endpoint);
            _transports.ResolveLogicalConnectionId(connection).Returns(connectionId);

            AuthStatus? status = null;
            IPacketSender sender = Substitute.For<IPacketSender>();
#pragma warning disable CA2012 // NSubstitute setup returns a fresh ValueTask inside lambda per invocation
            _ = sender.ReplyAsync(Arg.Any<IPacket>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    if (call.ArgAt<IPacket>(0) is SignInReply reply)
                    {
                        status = reply.Status;
                    }

                    return ValueTask.CompletedTask;
                });
#pragma warning restore CA2012
            IPacketContext<TPacket> context = Substitute.For<IPacketContext<TPacket>>();
            context.Packet.Returns(packet);
            context.Connection.Returns(connection);
            context.Sender.Returns(sender);
            context.CancellationToken.Returns(CancellationToken.None);

            await handle(context).ConfigureAwait(true);

            status.HasValue.Should().Be(answered, "every sign-in on a live line is answered, and only those");
            return new Seen(status ?? default, connectionId, connection);
        }
    }

    // Stands for a line that goes away while its password is being hashed.
    private sealed class LineClosingHasher(Action close) : IPasswordHasher
    {
        private readonly Pbkdf2PasswordHasher _inner = new();

        public bool ClosesTheLine { get; set; }

        public PasswordVerifier Hash(string password)
        {
            if (this.ClosesTheLine)
            {
                close();
            }

            return _inner.Hash(password);
        }

        public PasswordCheck Verify(string password, PasswordVerifier verifier) => _inner.Verify(password, verifier);
    }
}
