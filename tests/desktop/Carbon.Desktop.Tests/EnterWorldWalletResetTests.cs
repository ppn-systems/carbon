// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Economy;
using Carbon.Hosting.Configuration;
using Carbon.Hosting.Launch;
using Carbon.Hosting.Launch.Settings;
using Carbon.Hosting.Networking;
using Carbon.Hosting.Security;
using Carbon.Host.Tests;
using Carbon.Simulation.Clock;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Hosting;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Issue #410: the server pushes the wallet on entry, possibly before its reply, so the client may only forget the old
/// one before it asks to enter.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class EnterWorldWalletResetTests
{
    [Fact]
    public async Task EnterWorldAsync_ForgetsTheOldWalletBeforeTheRequestGoesOut()
    {
        ushort tcpPort;
        using (TcpListener listener = new(IPAddress.Loopback, 0))
        {
            listener.Start();
            tcpPort = (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
        }

        ushort udpPort;
        using (UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0)))
        {
            udpPort = (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
        }

        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        using TestAccounts authService = new(db.Accounts, db.Characters, new Pbkdf2PasswordHasher(), rememberTokens: db.RememberTokens);
        SessionTransportRegistry transports = new();
        HostRuntimeOptions file = new() { WorldSeed = 1337UL };
        ListenerSettings listeners = new() { WebSocketPort = 0, TcpPort = tcpPort, UdpPort = udpPort };
        string configDirectory = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        WorldDirectory worlds = TestWorld.CreateDirectoryOfOne(global::Carbon.Hosting.Composition.Steps.WireStep.CreateSinks(new StreamSender(transports, NullLogger<StreamSender>.Instance), NullLogger.Instance), d => d with
        {
            WorldSeed = file.WorldSeed,
            TickRate = FixedTickClock.WorldTickRate,
            ChunkDeltaStore = db.ChunkDeltas,
            CharacterStore = db.Characters,
            WorldRows = db.WorldRows,
            Economy = GameEconomy.LoadFromDirectory(configDirectory),
        });
        AuthoritativeWorld world = worlds.DefaultWorld;
        await world.InitializeFromStoreAsync().ConfigureAwait(true);

        NetworkApplication app = new TestHostNetwork(listeners, authService.Services, worlds, transports) { Config = GameConfigStore.Load(configDirectory) }.Build();
        await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);
        MultiplayerSession client = new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = tcpPort }, new PathOptions());

        try
        {
            (await client.RegisterAsync("127.0.0.1", tcpPort, "walletp", "password123").ConfigureAwait(true)).Succeeded.Should().BeTrue();
            bool created = (await client.CreateCharacterAsync("walleth", new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true)).Succeeded;
            created.Should().BeTrue();
            Guid characterId = (await client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;
            (await client.EnterWorldAsync(characterId).ConfigureAwait(true)).Succeeded.Should().BeTrue();

            LocalPlayerState local = client.Parts.Core.Local;
            using WalletChangedEvent old = new() { Sequence = ulong.MaxValue, Gold = 999 };
            local.Purse.Take(old).Should().BeTrue();

            // A request that is never answered: whatever the entry does after the reply does not run.
            using CancellationTokenSource cancelled = new();
            await cancelled.CancelAsync().ConfigureAwait(true);
            Func<Task> enter = () => client.EnterWorldAsync(characterId, ct: cancelled.Token);
            await enter.Should().ThrowAsync<OperationCanceledException>().ConfigureAwait(true);

            client.LocalPlayerGold.Should().Be(0);
            local.Purse.HasWalletSync.Should().BeFalse();
        }
        finally
        {
            await client.DisposeAsync().ConfigureAwait(true);
            await app.DeactivateAsync(CancellationToken.None).ConfigureAwait(true);
            await app.DisposeAsync().ConfigureAwait(true);
        }
    }
}
