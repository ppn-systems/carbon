// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.Clock;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Social;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Host;
using Carbon.Host.Composition;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Hosting;
using NSubstitute;
using Xunit;
using Carbon.Host.Tests;

namespace Carbon.Desktop.Tests;

/// <summary>What a real client does when a live server refuses its automatic sign-in.</summary>
public sealed class KickedReconnectTests
{
    [Fact]
    public Task AKickedClient_IsRefusedItsAutomaticSignIn_AndStopsTrying() => WithEnteredClientAsync(async live =>
    {
        (MultiplayerSession client, Func<int, float, Task> RunAsync, Func<float, Func<bool>, Task> RunUntilAsync, List<HudNotice> notices, CommandDispatcher commands, RoleCommandAuthorization authorization, _, _, _, _) = live;
        Task<CommandOutcome> kick = commands.ExecuteAsync(CommandCaller.CreateConsole(authorization.ResolveRole("owner")), "/kick hero");
        await RunUntilAsync(1f / 30f, () => kick.IsCompleted).ConfigureAwait(true);
        (await kick.ConfigureAwait(true)).Code.Should().Be(CommandFeedbackCode.PlayerKicked);

        string refused = GameText.Get("net.reconnect_auth_rejected");
        await RunUntilAsync(1f / 30f, () => notices.Any(n => n.Text == refused)).ConfigureAwait(true);
        notices.Should().ContainSingle(n => n.Text == refused);

        // Far longer than any reconnect back-off: a client still trying would sign in or be refused again.
        await RunAsync(40, 10f).ConfigureAwait(true);
        notices.Should().ContainSingle(n => n.Text == refused);
        client.IsAuthenticated.Should().BeFalse();
    });

    [Fact]
    public Task AClientTurnedAwayByAClosingServer_KeepsTrying_AndComesBackWhenItOpens() => WithEnteredClientAsync(async live =>
    {
        live.Auth.Doors.IsClosed = true;
        live.Transports.DisconnectSession(live.ConnectionId, "lost");

        // Long enough for several reconnect attempts, each of them refused.
        await live.RunAsync(400, 1f / 30f).ConfigureAwait(true);
        live.Client.IsAuthenticated.Should().BeFalse();
        live.Notices.Should().NotContain(n => n.Text == GameText.Get("net.reconnect_auth_rejected"));
        live.Notices.Should().ContainSingle(
            n => n.Text == GameText.Get("net.connection_lost"), "a refused reconnect is no second loss");

        // The host saves as it runs. A world alone refuses the stored row while a newer one waits (ADR-138).
        await live.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        live.Auth.Doors.IsClosed = false;
        await live.RunUntilAsync(1f / 30f, () => live.Client.IsAuthenticated).ConfigureAwait(true);

        live.Client.IsAuthenticated.Should().BeTrue("a closing server is a reason to try again, not to give up");
    });

    // A live server and a real client that has entered the world.
    private static async Task WithEnteredClientAsync(Func<LiveClient, Task> scenario)
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-kick-{Guid.NewGuid():N}.db");
        using SqliteConnectionFactory database = new($"Data Source={dbPath}");
        await new DatabaseSchema(database).EnsureAsync().ConfigureAwait(true);
        SqlCharacterStore characters = new(new SqliteDatabase(database));
        SqlAccountStore accounts = new(new SqliteDatabase(database));
        using TestAccounts auth = new(accounts, characters, new Pbkdf2PasswordHasher());
        SessionTransportRegistry transports = new();
        ushort tcpPort = FreeTcpPort();
        HostRuntimeOptions file = new() { WorldSeed = 1337UL, TileSize = 32f, Frequency = 0.0008f };
        ListenerSettings listeners = new()
        {
            WebSocketPort = 0,
            TcpPort = tcpPort,
            UdpPort = FreeUdpPort(),
        };
        WorldDirectory worlds = TestWorld.CreateDirectoryOfOne(global::Carbon.Host.Program.CreateWorldSinks(new StreamSender(transports, NullLogger<StreamSender>.Instance), NullLogger.Instance), d => d with
        {
            WorldSeed = file.WorldSeed,
            TileSize = file.TileSize,
            Frequency = file.Frequency,
            TickRate = FixedTickClock.WorldTickRate,
            ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(database)),
            CharacterStore = characters,
        });
        AuthoritativeWorld world = worlds.DefaultWorld;
        await world.InitializeFromStoreAsync().ConfigureAwait(true);

        RoleCommandAuthorization authorization = new(RoleCatalog.CreateDefault());
        ConnectionRoleTracker roles = new(authorization);
        ChatParts chat = new(new ChatRules(), Substitute.For<IChatOutboundSink>(), null, () => world.CurrentTick);
        CommandDispatcher commands = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = world,
            Loop = world,
            Sessions = world,
            Roster = chat.Roster,
            ChatModeration = chat.Moderator,
            OutboundSink = Substitute.For<ICommandOutboundSink>(),
            Authorization = authorization,
            RoleTracker = roles,
            Accounts = accounts,
            RememberTokens = new InMemoryRememberTokenStore(),
            DisconnectPort = transports,
            Kicked = auth.Kicked,
        });
        NetworkApplication app = Startup.Build(
            listeners,
            auth.Services,
            worlds,
            transports,
            NullLogger.Instance,
            GameConfigStore.Load(RepositoryPaths.ConfigDirectory),
            chat: new ChatRequestPorts(chat.Router(world), chat.BlockLists, chat.Answers),
            roleTracker: roles,
            commandDispatcher: commands,
            commandRoster: chat.Roster,
            commandAnswers: new global::Carbon.Host.Networking.Sinks.CommandAnswerPort(new StreamSender(transports, NullLogger<StreamSender>.Instance)));
        await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);
        ManualClock clock = new();
        MultiplayerSession client = new(new DesktopOptions { ServerHost = "127.0.0.1", ServerTcpPort = tcpPort, CharacterName = "hero" }, clock);
        try
        {
            (await client.RegisterAsync("127.0.0.1", tcpPort, "player", "password123").ConfigureAwait(true)).Succeeded.Should().BeTrue();
            bool created = (await client.CreateCharacterAsync("hero", new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true)).Succeeded;
            created.Should().BeTrue();
            Guid id = (await client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;
            (bool entered, _) = await client.EnterWorldAsync(id).ConfigureAwait(true);
            entered.Should().BeTrue();

            List<HudNotice> notices = [];
            async Task RunAsync(int frames, float frameSeconds)
            {
                for (int i = 0; i < frames; i++)
                {
                    Frame(frameSeconds);
                    await Task.Delay(15).ConfigureAwait(true);
                }
            }

            // What the server and the sockets still owe: frames run until it is there; the test asserts it afterwards.
            async Task RunUntilAsync(float frameSeconds, Func<bool> until) =>
                _ = await Eventually.HoldsAsync(until, () => Frame(frameSeconds), pauseMilliseconds: 15).ConfigureAwait(true);

            void Frame(float frameSeconds)
            {
                clock.Advance(TimeSpan.FromSeconds(frameSeconds));
                client.Update(frameSeconds, Vector2.Zero, sprint: false);
                world.StepFixedTick();
                client.DrainHudNotifications(notices);
            }

            await RunAsync(20, 1f / 30f).ConfigureAwait(true);
            client.IsAuthenticated.Should().BeTrue();
            // A lone world has no presence fan-out; the host's directory is what puts a player on the roster.
            PlayerState state = world.Players.Values.Single();
            chat.Presence.OnPlayerEntered(state.Session.ConnectionId, id, "hero", state.Session.PlayerNetworkId);

            await scenario(new LiveClient(client, RunAsync, RunUntilAsync, notices, commands, authorization, auth, transports, world, state.Session.ConnectionId)).ConfigureAwait(true);
        }
        finally
        {
            await client.DisposeAsync().ConfigureAwait(true);
            await app.DeactivateAsync(CancellationToken.None).ConfigureAwait(true);
            await app.DisposeAsync().ConfigureAwait(true);
            SqliteConnection.ClearAllPools();
            File.Delete(dbPath);
        }
    }

    private sealed record LiveClient(
        MultiplayerSession Client,
        Func<int, float, Task> RunAsync,
        Func<float, Func<bool>, Task> RunUntilAsync,
        List<HudNotice> Notices,
        CommandDispatcher Commands,
        RoleCommandAuthorization Authorization,
        TestAccounts Auth,
        SessionTransportRegistry Transports,
        AuthoritativeWorld World,
        ulong ConnectionId);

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
