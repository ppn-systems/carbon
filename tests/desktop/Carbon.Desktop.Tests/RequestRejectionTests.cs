// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Abstractions.World.Sinks;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Networking.Player;
using System.Reflection;
using System.Collections.Generic;
using Carbon.Simulation.Clock;
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Crafting;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Session;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using Carbon.Testing;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Codec.Pooling;
using Nalix.Hosting;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;
using Carbon.Host.Tests;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A server that refuses a request with a FAIL directive (rate limit) ends the client's wait at once with the
/// "too fast" message; a request nobody answers still times out as before.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class RequestRejectionTests
{
    // The requests under test wait 4 to 5 s for a reply, so an answer within this proves the wait was cut short.
    private static readonly TimeSpan s_atOnce = TimeSpan.FromSeconds(2);

    // More than any handler's burst (5), so the limit is certain to be hit.
    private const int Attempts = 40;

    [Fact]
    public async Task Login_RateLimited_SaysTooFastAtOnceInsteadOfUnreachable()
    {
        LiveHost host = await LiveHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        MultiplayerSession client = new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = host.TcpPort }, new PathOptions());
        await using (client.ConfigureAwait(true))
        {
            string tooFast = GameText.Get("net.rate_limited");
            AuthenticationOutcome outcome = default!;
            Stopwatch clock = new();
            for (int i = 0; i < Attempts; i++)
            {
                clock.Restart();
                outcome = await client.LoginAsync("127.0.0.1", host.TcpPort, "nobody_here", "password123").ConfigureAwait(true);
                if (outcome.Status == AuthenticationStatus.TooFast)
                {
                    break;
                }
            }

            outcome.Status.Should().Be(AuthenticationStatus.TooFast);
            outcome.Succeeded.Should().BeFalse();
            outcome.CredentialsRejected.Should().BeFalse("a rejection is not a wrong password");
            clock.Elapsed.Should().BeLessThan(s_atOnce);
        }
    }

    [Fact]
    public async Task ProfileCheck_RateLimited_SaysTooFastAtOnce()
    {
        LiveHost host = await LiveHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        MultiplayerSession client = new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = host.TcpPort }, new PathOptions());
        await using (client.ConfigureAwait(true))
        {
            string tooFast = GameText.Get("net.rate_limited");
            ProfileStatusOutcome outcome = default;
            Stopwatch clock = new();
            for (int i = 0; i < Attempts; i++)
            {
                clock.Restart();
                outcome = await client.CheckProfileStatusAsync("127.0.0.1", host.TcpPort, "nobody_here").ConfigureAwait(true);
                if (outcome.Message == tooFast)
                {
                    break;
                }
            }

            outcome.Message.Should().Be(tooFast);
            clock.Elapsed.Should().BeLessThan(s_atOnce);
        }
    }

    [Fact]
    public async Task Repair_RateLimited_ReportsTooFastAtOnceAndFreesThePendingFlag()
    {
        LiveHost host = await LiveHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        ServerConnection connection = Transport();
        await using ConfiguredAsyncDisposable scope = connection.ConfigureAwait(true);
        TcpSession tcp = await SignInAsync(connection, host.TcpPort, "repair_tester").ConfigureAwait(true);
        string? notice = null;
        RepairSession repair = new(Outbox.Over(tcp), text => notice = text, static _ => { });
        Stopwatch clock = new();

        for (int i = 0; i < Attempts && repair.LastResult.Status != OpStatus.RateLimited; i++)
        {
            uint serial = repair.ResultSerial;
            notice = null;
            clock.Restart();
            repair.TryRepair(0, 1, 1, RepairVenue.Station).Should().BeTrue("the previous request must not stay pending");
            await Eventually.UntilAsync(() => repair.ResultSerial != serial && !repair.IsPending && notice is not null, "the server answers the request").ConfigureAwait(true);
        }

        repair.LastResult.Status.Should().Be(OpStatus.RateLimited);
        notice.Should().Be(GameText.Get("net.rate_limited"));
        clock.Elapsed.Should().BeLessThan(s_atOnce);
        repair.IsPending.Should().BeFalse();
    }

    [Fact]
    public async Task ForgeUpgrade_RateLimited_ReportsRateLimitedAtOnce()
    {
        LiveHost host = await LiveHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        ServerConnection connection = Transport();
        await using ConfiguredAsyncDisposable scope = connection.ConfigureAwait(true);
        TcpSession tcp = await SignInAsync(connection, host.TcpPort, "forge_tester").ConfigureAwait(true);
        MultiplayerSession client = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable clientScope = client.ConfigureAwait(true);
        AnvilRequests forge = Forge(() => tcp, client);
        string tooFast = GameText.Get(RequestRejections.TooFastKey);
        List<HudNotice> notices = [];
        Stopwatch clock = new();

        for (int i = 0; i < Attempts && !notices.Exists(n => n.Text == tooFast); i++)
        {
            notices.Clear();
            clock.Restart();
            forge.SendUpgrade(0, 0);
            await Eventually.UntilAsync(
                () =>
                {
                    client.DrainHudNotifications(notices);
                    return notices.Count > 0;
                },
                "the server answers the request").ConfigureAwait(true);
        }

        notices.Should().Contain(n => n.Text == tooFast);
        clock.Elapsed.Should().BeLessThan(s_atOnce);
    }

    [Fact]
    public async Task Repair_NoReply_TimesOutAsAPlainFailure()
    {
        using TcpListener silent = new(IPAddress.Loopback, 0);
        using TcpSession tcp = await ConnectToSilentServerAsync(silent).ConfigureAwait(true);
        string? notice = null;
        RepairSession repair = new(Outbox.Over(tcp), text => notice = text, static _ => { });
        Stopwatch clock = Stopwatch.StartNew();

        repair.TryRepair(0, 1, 1, RepairVenue.Station).Should().BeTrue();
        await Eventually.UntilAsync(() => notice is not null, "the server answers the request").ConfigureAwait(true);

        clock.Elapsed.Should().BeGreaterThan(s_atOnce, "only a rejection cuts the wait short");
        repair.LastResult.Status.Should().Be(OpStatus.Invalid);
        notice.Should().Be(GameText.Get("repair.error.failed"));
        repair.IsPending.Should().BeFalse();
    }

    [Fact]
    public async Task ForgeUpgrade_NoReply_TimesOutSilently()
    {
        using TcpListener silent = new(IPAddress.Loopback, 0);
        using TcpSession tcp = await ConnectToSilentServerAsync(silent).ConfigureAwait(true);
        MultiplayerSession client = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable clientScope = client.ConfigureAwait(true);
        AnvilRequests forge = Forge(() => tcp, client);

        forge.SendUpgrade(0, 0);

        // Past the 4 s request timeout: the absence of a callback is the behaviour under test.
        await Task.Delay(TimeSpan.FromSeconds(5)).ConfigureAwait(true);
        List<HudNotice> notices = [];
        client.DrainHudNotifications(notices);
        notices.Should().BeEmpty();
    }

    // The forge of a client that is not signed in, sending over the test's own connection.
    private static AnvilRequests Forge(Func<TcpSession?> tcp, MultiplayerSession client)
    {
        T Part<T>(string field) => (T)typeof(MultiplayerSession).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(client)!;
        ForgeNotices notices = new(Part<LocalAvatar>("_avatar"), Part<GameConfigSession>("_gameData").Items, Part<InventoryGainTracker>("_gains"), Part<SessionFeedback>("_feedback"));
        return new AnvilRequests(
            new PacketOutbox(tcp, static () => false),
            new ForgeResults(Part<InventoryBag>("_bag"), notices),
            notices,
            new ItemRequestNumbers(),
            static _ => { });
    }

    private static ServerConnection Transport() => new(null, (_, _) => { }, (_, _) => { }, _ => { }, new ManualClock(), CancellationToken.None);

    private static async Task<TcpSession> SignInAsync(ServerConnection connection, ushort port, string username)
    {
        TcpSession tcp = await connection.OpenAsync("127.0.0.1", port, static () => { }, CancellationToken.None).ConfigureAwait(false);
        using PacketScope<AuthRegister> lease = PacketFactory<AuthRegister>.Acquire();
        lease.Value.Username = username;
        lease.Value.Password = "password123";
        lease.Value.ClientProtocolVersion = WireProtocol.Version;
        using AuthResult result = await tcp.RequestAsync<AuthResult>(
            lease.Value,
            RequestOptions.Default.WithTimeout(5000).WithEncrypt(true),
            predicate: null,
            CancellationToken.None).ConfigureAwait(false);
        result.Status.Should().Be(AuthStatus.Ok);
        return tcp;
    }

    // Accepts the connection at the socket level and never reads or answers.
    private static async Task<TcpSession> ConnectToSilentServerAsync(TcpListener silent)
    {
        silent.Start();
        ushort port = (ushort)((IPEndPoint)silent.LocalEndpoint).Port;
        TcpSession tcp = new(new TransportOptions { Address = "127.0.0.1", Port = port }, null);
        await tcp.ConnectAsync("127.0.0.1", port, CancellationToken.None).ConfigureAwait(false);
        return tcp;
    }

    private sealed class LiveHost : IAsyncDisposable
    {
        private readonly string _root;
        private readonly SqliteConnectionFactory _database;
        private readonly TestAccounts _auth;
        private readonly NetworkApplication _app;
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _ticking;

        private LiveHost(string root, SqliteConnectionFactory database, TestAccounts auth, NetworkApplication app, AuthoritativeWorld world, ushort tcpPort)
        {
            _root = root;
            _database = database;
            _auth = auth;
            _app = app;
            this.TcpPort = tcpPort;
            _ticking = TickAsync(world, _stop.Token);
        }

        public ushort TcpPort { get; }

        public static async Task<LiveHost> StartAsync()
        {
            string root = Path.Combine(Path.GetTempPath(), $"carbon-rejection-{Guid.NewGuid():N}");
            _ = Directory.CreateDirectory(root);
            SqliteConnectionFactory database = new($"Data Source={Path.Combine(root, "world.db")}");
            await new DatabaseSchema(database).EnsureAsync().ConfigureAwait(false);
            SqlCharacterStore characters = new(new SqliteDatabase(database));
            TestAccounts auth = new(new SqlAccountStore(new SqliteDatabase(database)), characters, new Pbkdf2PasswordHasher());
            SessionTransportRegistry registry = new();
            WorldSinks sink = global::Carbon.Host.Composition.WireStep.CreateSinks(new StreamSender(registry, NullLogger<StreamSender>.Instance), NullLogger.Instance);
            ushort tcpPort = FreeTcpPort();
            HostRuntimeOptions file = new();
            ListenerSettings listeners = new() { WebSocketPort = 0, TcpPort = tcpPort, UdpPort = FreeUdpPort() };
            WorldDirectory worlds = TestWorld.CreateDirectoryOfOne(sink, d => d with
            {
                WorldSeed = file.WorldSeed,
                TickRate = FixedTickClock.WorldTickRate,
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(database)),
                CharacterStore = characters,
                WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: new SqlChunkDeltaStore(new SqliteDatabase(database))),
            });
            AuthoritativeWorld world = worlds.DefaultWorld;
            await world.InitializeFromStoreAsync().ConfigureAwait(false);
            NetworkApplication app = new TestHostNetwork(listeners, auth.Services, worlds, registry).Build();
            await app.ActivateAsync(CancellationToken.None).ConfigureAwait(false);
            return new LiveHost(root, database, auth, app, world, tcpPort);
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync().ConfigureAwait(false);
            await _ticking.ConfigureAwait(false);
            _stop.Dispose();
            await _app.DeactivateAsync(CancellationToken.None).ConfigureAwait(false);
            await _app.DisposeAsync().ConfigureAwait(false);
            _auth.Dispose();
            _database.Dispose();
            SqliteConnection.ClearAllPools();
            Directory.Delete(_root, recursive: true);
        }

        // World commands are answered on the tick: without one the command queue fills and refuses by itself.
        private static async Task TickAsync(AuthoritativeWorld world, CancellationToken stop)
        {
            using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(20));
            try
            {
                while (await timer.WaitForNextTickAsync(stop).ConfigureAwait(false))
                {
                    world.StepFixedTick();
                }
            }
            catch (OperationCanceledException)
            {
                // The host is shutting down.
            }
        }

        private static ushort FreeTcpPort()
        {
            using TcpListener listener = new(IPAddress.Loopback, 0);
            listener.Start();
            return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
        }

        private static ushort FreeUdpPort()
        {
            using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
            return (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
        }
    }
}
