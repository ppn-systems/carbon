// Copyright (c) 2026 PPN Systems. All rights reserved.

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
using Carbon.Application.Identity;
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
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Hosting;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A kick over a live server and a real client: the client's own sign-in is refused and it stops trying.</summary>
public sealed class KickedReconnectTests
{
    [Fact]
    public async Task AKickedClient_IsRefusedItsAutomaticSignIn_AndStopsTrying()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-kick-{Guid.NewGuid():N}.db");
        using SqliteConnectionFactory database = new($"Data Source={dbPath}");
        await new SqliteSchemaMigrator(database).MigrateAsync().ConfigureAwait(true);
        SqliteCharacterStore characters = new(database);
        SqliteAccountStore accounts = new(database);
        using AuthService auth = new(accounts, characters, new Pbkdf2PasswordHasher());
        SessionTransportRegistry transports = new();
        ushort tcpPort = FreeTcpPort();
        HostRuntimeOptions options = new()
        {
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = 30,
            WebSocketPort = 0,
            TcpPort = tcpPort,
            UdpPort = FreeUdpPort(),
        };
        AuthoritativeWorld world = new(
            options.WorldSeed,
            options.TileSize,
            options.Frequency,
            options.TickRate,
            new SqliteChunkDeltaStore(database),
            characters,
            new WorldOutboundSink(transports, NullLogger<WorldOutboundSink>.Instance));
        await world.InitializeFromStoreAsync().ConfigureAwait(true);

        RoleCommandAuthorization authorization = new(RoleCatalog.CreateDefault());
        ConnectionRoleTracker roles = new(authorization);
        ChatService chat = new(new ChatRules(), Substitute.For<IChatOutboundSink>(), world, null, () => world.CurrentTick);
        CommandDispatcher commands = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = world,
            Roster = chat,
            ChatModeration = chat,
            OutboundSink = Substitute.For<ICommandOutboundSink>(),
            Authorization = authorization,
            RoleTracker = roles,
            Accounts = accounts,
            RememberTokens = new InMemoryRememberTokenStore(),
            DisconnectPort = transports,
            Kicked = auth.Kicked,
        });
        NetworkApplication app = Startup.Build(
            options,
            auth,
            world,
            transports,
            NullLogger.Instance,
            GameConfigStore.Load(RepositoryPaths.ConfigDirectory),
            chat: chat,
            roleTracker: roles,
            commandDispatcher: commands,
            commandRoster: chat);
        await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);
        MultiplayerSession client = new(new DesktopOptions { ServerHost = "127.0.0.1", ServerTcpPort = tcpPort, CharacterName = "hero" });
        try
        {
            (await client.RegisterAsync("127.0.0.1", tcpPort, "player", "password123").ConfigureAwait(true)).Succeeded.Should().BeTrue();
            (bool created, _) = await client.CreateCharacterAsync("hero", new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true);
            created.Should().BeTrue();
            Guid id = (await client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;
            (bool entered, _) = await client.EnterWorldAsync(id).ConfigureAwait(true);
            entered.Should().BeTrue();

            List<HudNotice> notices = [];
            async Task RunAsync(int frames, float frameSeconds, Func<bool>? until = null)
            {
                for (int i = 0; i < frames && until?.Invoke() != true; i++)
                {
                    client.Update(frameSeconds, Vector2.Zero, sprint: false);
                    world.StepFixedTick();
                    client.DrainHudNotifications(notices);
                    await Task.Delay(15).ConfigureAwait(true);
                }
            }

            await RunAsync(20, 1f / 30f).ConfigureAwait(true);
            client.IsAuthenticated.Should().BeTrue();
            // A lone world has no presence fan-out; the host's directory is what puts a player on the roster.
            PlayerState state = world.Players.Values.Single();
            chat.OnPlayerEntered(state.Session.ConnectionId, id, "hero", state.Session.PlayerNetworkId);

            Task<CommandOutcome> kick = commands.ExecuteAsync(CommandCaller.CreateConsole(authorization.ResolveRole("owner")), "/kick hero");
            await RunAsync(200, 1f / 30f, () => kick.IsCompleted).ConfigureAwait(true);
            (await kick.ConfigureAwait(true)).Code.Should().Be(CommandFeedbackCode.PlayerKicked);

            string refused = GameText.Get("net.reconnect_auth_rejected");
            await RunAsync(600, 1f / 30f, () => notices.Any(n => n.Text == refused)).ConfigureAwait(true);
            notices.Should().ContainSingle(n => n.Text == refused);

            // Far longer than any reconnect back-off: a client still trying would sign in or be refused again.
            await RunAsync(40, 10f).ConfigureAwait(true);
            notices.Should().ContainSingle(n => n.Text == refused);
            client.IsAuthenticated.Should().BeFalse();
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
