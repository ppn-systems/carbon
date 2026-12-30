// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks;
using Carbon.Simulation.Clock;
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Data;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.World;
using Carbon.Host.Networking;
using Carbon.Host.Launch;
using Carbon.Host.Security;
using Carbon.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Hosting;
using Carbon.Host.Tests;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A host on real sockets whose world is stepped on a timer, for what a server refuses.</summary>
internal sealed class RefusingHost : IAsyncDisposable
{
    private readonly CarbonDatabase _database;
    private readonly TestAccounts _auth;
    private readonly NetworkApplication _app;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _ticking;

    private RefusingHost(CarbonDatabase database, TestAccounts auth, NetworkApplication app, AuthoritativeWorld world, ushort tcpPort)
    {
        _database = database;
        _auth = auth;
        _app = app;
        this.TcpPort = tcpPort;
        _ticking = TickAsync(world, _stop.Token);
    }

    public ushort TcpPort { get; }

    public static async Task<RefusingHost> StartAsync()
    {
        CarbonDatabase database = CarbonDatabase.CreateInMemory();
        CharacterStore characters = database.Characters;
        TestAccounts auth = new(database.Accounts, characters, new Pbkdf2PasswordHasher());
        SessionTransportRegistry registry = new();
        WorldSinks sink = global::Carbon.Host.Composition.WireStep.CreateSinks(new StreamSender(registry, NullLogger<StreamSender>.Instance), NullLogger.Instance);
        ushort tcpPort = FreeTcpPort();
        HostRuntimeOptions file = new();
        ListenerSettings listeners = new() { WebSocketPort = 0, TcpPort = tcpPort, UdpPort = FreeUdpPort() };
        WorldDirectory worlds = TestWorld.CreateDirectoryOfOne(sink, d => d with
        {
            WorldSeed = file.WorldSeed,
            TickRate = FixedTickClock.WorldTickRate,
            ChunkDeltaStore = database.ChunkDeltas,
            CharacterStore = characters,
            WorldRows = database.WorldRows,
        });
        AuthoritativeWorld world = worlds.DefaultWorld;
        await world.InitializeFromStoreAsync().ConfigureAwait(false);
        NetworkApplication app = new TestHostNetwork(listeners, auth.Services, worlds, registry).Build();
        await app.ActivateAsync(CancellationToken.None).ConfigureAwait(false);
        return new RefusingHost(database, auth, app, world, tcpPort);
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
