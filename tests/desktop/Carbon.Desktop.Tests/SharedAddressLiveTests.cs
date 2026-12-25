// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Creatures;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Session;
using Carbon.Economy;
using Carbon.Host;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;
using Nalix.Environment.Configuration;
using Nalix.Environment.IO;
using Nalix.Framework.Injection;
using Nalix.Hosting;
using Nalix.Runtime.Middleware.Standard;
using Nalix.Runtime.Options;
using Nalix.Runtime.Throttling;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Twelve real clients on one address against a live host. The request limits are the ones a first run seeds, or the
/// network package's own. The connection quota exempts loopback, so <c>NetworkLimitDefaultsTests</c> holds it.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class SharedAddressLiveTests
{
    private const int Players = 12;
    private const string Password = "password123";

    [Fact]
    public async Task TwelvePlayersOnOneAddress_WalkAndAttack_NoneIsRefused()
    {
        Host host = await Host.StartAsync(SeededLimits()).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable scope = host.ConfigureAwait(true);

        (await host.PlayAsync(seconds: 6).ConfigureAwait(true)).Should().Be(Players);
    }

    [Fact]
    public async Task TwelvePlayersOnOneAddress_UnderThePackagesLimits_AreRefused()
    {
        Host host = await Host.StartAsync(new TokenBucketOptions()).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable scope = host.ConfigureAwait(true);

        (await host.PlayAsync(seconds: 1).ConfigureAwait(true)).Should().BeLessThan(Players);
    }

    [Fact]
    public async Task ARefusedHandshake_EndsAtOnce_AndSaysHowLongToWait()
    {
        TokenBucketOptions onlyOne = new() { CapacityTokens = 1, RefillTokensPerSecond = 0.001 };
        Host host = await Host.StartAsync(onlyOne).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable scope = host.ConfigureAwait(true);
        MultiplayerSession first = host.NewClient();
        _ = await first.CheckProfileStatusAsync("127.0.0.1", host.Port, "player0").ConfigureAwait(true);
        MultiplayerSession second = host.NewClient();

        AuthenticationOutcome outcome = await second.LoginAsync("127.0.0.1", host.Port, "player1", Password)
            .WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(true);

        outcome.Succeeded.Should().BeFalse();
        string expected = GameText.Format("net.server_busy_wait", new TextArg("seconds", "#"));
        outcome.Message.Should().MatchRegex("^" + System.Text.RegularExpressions.Regex.Escape(expected).Replace("\\#", "[0-9]+", StringComparison.Ordinal) + "$");
    }

    [Fact]
    public async Task ManyConnectionsOfOneAddress_GetNoMoreRegistrationsOrPasswordTries()
    {
        Host host = await Host.StartAsync(SeededLimits()).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable scope = host.ConfigureAwait(true);
        MultiplayerSession[] clients = [.. Enumerable.Range(0, Players).Select(_ => host.NewClient())];

        AuthenticationOutcome[] registrations = await Task.WhenAll(clients.Select((client, i) =>
            client.RegisterAsync("127.0.0.1", host.Port, $"newcomer{i}", Password))).ConfigureAwait(true);
        int verifiedBefore = host.Hasher.Verifications;
        _ = await Task.WhenAll(clients.Select(client => client.LoginAsync("127.0.0.1", host.Port, "player0", "wrong-password")))
            .ConfigureAwait(true);

        registrations.Count(r => r.Succeeded).Should().Be(5, "one address registers five accounts in ten minutes");
        (host.Hasher.Verifications - verifiedBefore).Should().Be(5, "one address gets five tries at one account's password");
    }

    /// <summary>The request limits a first run writes.</summary>
    private static TokenBucketOptions SeededLimits()
    {
        string path = Path.Combine(Directories.ConfigurationDirectory, $"shared-address-{Guid.NewGuid():N}.ini");
        _ = Directory.CreateDirectory(Directories.ConfigurationDirectory);
        File.WriteAllText(path, "[Hosting]\n");
        try
        {
            using ConfigurationManager manager = new();
            manager.SetConfigFilePath(path, autoReload: false);
            Startup.SeedDefaultNetworkOptions(manager);
            return manager.Get<TokenBucketOptions>();
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A host with <see cref="Players"/> accounts, under the given request limits until it is disposed.</summary>
    private sealed class Host : IAsyncDisposable
    {
        private readonly string _directory = Directory.CreateTempSubdirectory("carbon-shared-address-").FullName;
        private readonly List<MultiplayerSession> _clients = [];
        private readonly Action _restoreLimits;
        private SqliteConnectionFactory _database = null!;
        private AuthService _auth = null!;
        private AuthoritativeWorld _world = null!;
        private NetworkApplication _app = null!;

        private Host(TokenBucketOptions limits) => _restoreLimits = Apply(limits);

        public ushort Port { get; private set; }

        public CountingHasher Hasher { get; } = new();

        public static async Task<Host> StartAsync(TokenBucketOptions limits)
        {
            Host host = new(limits);
            host._database = new SqliteConnectionFactory($"Data Source={Path.Combine(host._directory, "world.db")}");
            await new SqliteSchema(host._database).EnsureAsync().ConfigureAwait(true);
            SqliteCharacterStore characters = new(host._database);
            host._auth = new AuthService(new SqliteAccountStore(host._database), characters, host.Hasher);
            for (int i = 0; i < Players; i++)
            {
                // No address, so these do not use up the registrations of the one the clients come from.
                _ = await host._auth.RegisterAsync($"player{i}", Password, WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
            }

            host.Port = FreeTcpPort();
            HostRuntimeOptions options = new()
            {
                WorldSeed = 1337UL,
                TileSize = 32f,
                Frequency = 0.0008f,
                TickRate = 30,
                WebSocketPort = 0,
                TcpPort = host.Port,
                UdpPort = FreeUdpPort(),
            };
            string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
            CreatureContent creatures = CreatureContent.LoadDefault();
            creatures.Spawning.PlayerBudget = 0;
            SessionTransportRegistry transports = new();
            host._world = new AuthoritativeWorld(new AuthoritativeWorldDependencies
            {
                WorldSeed = options.WorldSeed,
                TileSize = options.TileSize,
                Frequency = options.Frequency,
                TickRate = options.TickRate,
                ChunkDeltaStore = new SqliteChunkDeltaStore(host._database),
                CharacterStore = characters,
                OutboundSink = new WorldOutboundSink(transports, NullLogger<WorldOutboundSink>.Instance),
                Economy = GameEconomy.LoadFromDirectory(config),
                Creatures = creatures,
                // Moves with the ticks, from 12:30: no world event falls into an hour of them.
                Time = new TickClock(ManualClock.DefaultStart, options.TickRate, () => host._world.CurrentTick, 60UL * 60UL * 30UL),
            });
            await host._world.InitializeFromStoreAsync().ConfigureAwait(true);
            host._app = Startup.Build(options, host._auth, host._world, transports, NullLogger.Instance, GameConfigStore.Load(config));
            await host._app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);
            return host;
        }

        public MultiplayerSession NewClient()
        {
            string directory = Path.Combine(_directory, _clients.Count.ToString(CultureInfo.InvariantCulture));
            MultiplayerSession client = new(new DesktopOptions
            {
                ServerHost = "127.0.0.1",
                ServerTcpPort = this.Port,
                CharacterName = "hero",
                AccountFile = Path.Combine(directory, "account.ini"),
                ConfigCacheDirectory = Path.Combine(directory, "config"),
                ServerAssetCacheDirectory = Path.Combine(directory, "assets"),
            });
            _clients.Add(client);
            return client;
        }

        /// <summary>
        /// Signs every player in and into the world, then walks and attacks with all of them. Returns how many got in,
        /// stayed connected and were moved by the server.
        /// </summary>
        public async Task<int> PlayAsync(int seconds)
        {
            List<MultiplayerSession> entered = [];
            for (int i = 0; i < Players; i++)
            {
                MultiplayerSession client = this.NewClient();
                AuthenticationOutcome signIn = await client.LoginAsync("127.0.0.1", this.Port, $"player{i}", Password).ConfigureAwait(true);
                if (signIn.Succeeded)
                {
                    try
                    {
                        (bool created, _) = await client.CreateCharacterAsync($"hero{i}", new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true);
                        Guid id = (await client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;
                        (bool inWorld, _) = await client.EnterWorldAsync(id).ConfigureAwait(true);
                        if (created && inWorld)
                        {
                            entered.Add(client);
                        }
                    }
                    catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or ArgumentOutOfRangeException)
                    {
                        // Refused on the way in: it does not count.
                    }
                }

                // The ones already in keep playing while the next one joins, as people on one connection do.
                await this.FramesAsync(entered, 15).ConfigureAwait(true);
            }

            Vector2[] start = [.. this.Positions()];
            await this.FramesAsync(entered, seconds * 30).ConfigureAwait(true);

            int moved = this.Positions().Count(position => !start.Contains(position));
            return Math.Min(entered.Count(c => c.IsConnected), moved);
        }

        private IEnumerable<Vector2> Positions() => _world.Players.Values.Select(p => _world.Simulation.Entities.GetTransform(p.Entity).Position);

        private async Task FramesAsync(List<MultiplayerSession> players, int frames)
        {
            for (int frame = 0; frame < frames; frame++)
            {
                // Back and forth, so a wall or water beside one spawn does not decide the result.
                Vector2 heading = (frame / 45 % 4) switch { 0 => Vector2.UnitX, 1 => -Vector2.UnitY, 2 => -Vector2.UnitX, _ => Vector2.UnitY };
                foreach (MultiplayerSession client in players)
                {
                    client.Update(1.0 / 30.0, heading, sprint: false);
                    if (frame % 3 == 0)
                    {
                        _ = client.TryTriggerPrimaryAction(client.LocalPlayerInterpolatedPosition + (heading * 24f), out _);
                        client.SelectHotbarSlot((byte)(frame / 3 % 9));
                    }
                }

                _world.StepFixedTick();
                await Task.Delay(TimeSpan.FromSeconds(1.0 / 30.0)).ConfigureAwait(true);
            }
        }

        public async ValueTask DisposeAsync()
        {
            foreach (MultiplayerSession client in _clients)
            {
                await client.DisposeAsync().ConfigureAwait(true);
            }

            await _app.DeactivateAsync(CancellationToken.None).ConfigureAwait(true);
            await _app.DisposeAsync().ConfigureAwait(true);
            _auth.Dispose();
            _database.Dispose();
            SqliteConnection.ClearAllPools();
            Directory.Delete(_directory, recursive: true);
            _restoreLimits();
        }

        /// <summary>The limiter reads the process's options when the host is built.</summary>
        private static Action Apply(TokenBucketOptions limits)
        {
            DropLimiters();
            TokenBucketOptions live = ConfigurationManager.Instance.Get<TokenBucketOptions>();
            (RateLimitPartition partition, int capacity, double refill, int multiplier) =
                (live.Partition, live.CapacityTokens, live.RefillTokensPerSecond, live.EndpointAggregateMultiplier);
            (live.Partition, live.CapacityTokens, live.RefillTokensPerSecond, live.EndpointAggregateMultiplier) =
                (limits.Partition, limits.CapacityTokens, limits.RefillTokensPerSecond, limits.EndpointAggregateMultiplier);
            return () =>
            {
                (live.Partition, live.CapacityTokens, live.RefillTokensPerSecond, live.EndpointAggregateMultiplier) =
                    (partition, capacity, refill, multiplier);
                DropLimiters();
            };
        }

        /// <summary>The process keeps the limiter it built first, with the options and the spent budget of that run.</summary>
        private static void DropLimiters()
        {
            _ = InstanceManager.Instance.RemoveInstance(typeof(TokenBucketLimiter));
            _ = InstanceManager.Instance.RemoveInstance(typeof(PolicyRateLimiter));
            _ = InstanceManager.Instance.RemoveInstance(typeof(RateLimitMiddleware));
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

    private sealed class CountingHasher : IPasswordHasher
    {
        private readonly Pbkdf2PasswordHasher _inner = new();
        private int _verifications;

        public int Verifications => Volatile.Read(ref _verifications);

        public void HashPassword(string password, out Bytes32 hash, out byte[] salt) => _inner.HashPassword(password, out hash, out salt);

        public bool Verify(string password, in Bytes32 expectedHash, ReadOnlySpan<byte> salt)
        {
            _ = Interlocked.Increment(ref _verifications);
            return _inner.Verify(password, expectedHash, salt);
        }
    }
}
