// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Framework.Injection;
using Nalix.Framework.Memory.Buffers;
using Nalix.Hosting;
using Nalix.Hosting.Protocols;
using Nalix.Network.Connections;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// A server of the network package alone that keeps sessions to be resumed, which the game server does not. It answers
/// the package's own pings and nothing else.
/// </summary>
internal sealed class ResumingServer : IAsyncDisposable
{
    private readonly NetworkApplication _app;

    private ResumingServer(NetworkApplication app, ushort port) => (_app, this.Port) = (app, port);

    public ushort Port { get; }

    public int ConnectionCount => InstanceManager.Instance.GetExistingInstance<IConnectionHub>()!.ListConnections().Count;

    public static async Task<ResumingServer> StartAsync(ushort port)
    {
        // The instances the process already has: registering another one disposes the previous one.
#pragma warning disable CA2000 // InstanceManager owns both and disposes them.
        NetworkApplication app = NetworkApplication.CreateBuilder()
            .UseSessions()
            .UseTimeSync()
            .UseSystemControl()
            .UseSecureConnections()
            .UseConnectionHub(InstanceManager.Instance.GetExistingInstance<IConnectionHub>() ?? new ConnectionHub())
            .UseBufferPoolManager(InstanceManager.Instance.GetExistingInstance<IBufferPoolManager>() ?? new BufferPoolManager())
            .MapTcp<DefaultProtocol>()
                .OnPort(port)
                .Bind()
            .Build();
#pragma warning restore CA2000
        await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);
        return new ResumingServer(app, port);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DeactivateAsync(CancellationToken.None).ConfigureAwait(true);
        await _app.DisposeAsync().ConfigureAwait(true);
    }
}
