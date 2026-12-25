// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// Passes TCP on to a server from a loopback address of its own. The server keeps request limits and lockouts per
/// address for the whole process, so a test that trips one through a relay leaves <c>127.0.0.1</c> to the others.
/// </summary>
internal sealed class LoopbackRelay : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly IPAddress _from;
    private readonly ushort _serverPort;
    private readonly List<Task> _pumps = [];
    private readonly Task _accepting;
    private long _serverDelayTicks;

    public LoopbackRelay(string fromAddress, ushort serverPort)
    {
        _from = IPAddress.Parse(fromAddress);
        _serverPort = serverPort;
        _listener.Start();
        this.Port = (ushort)((IPEndPoint)_listener.LocalEndpoint).Port;
        _accepting = this.AcceptAsync();
    }

    public ushort Port { get; }

    /// <summary>Gets or sets how long the relay holds what the server sends: a server that answers late.</summary>
    public TimeSpan ServerDelay
    {
        get => TimeSpan.FromTicks(Interlocked.Read(ref _serverDelayTicks));
        set => Interlocked.Exchange(ref _serverDelayTicks, value.Ticks);
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _accepting.ConfigureAwait(false);
        await Task.WhenAll(_pumps).ConfigureAwait(false);
        _listener.Dispose();
        _stop.Dispose();
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                Socket client = await _listener.AcceptSocketAsync(_stop.Token).ConfigureAwait(false);
                _pumps.Add(this.RelayAsync(client));
            }
        }
        catch (OperationCanceledException)
        {
            // The relay is closing.
        }
    }

    private async Task RelayAsync(Socket client)
    {
        using Socket owned = client;
        using Socket server = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        server.Bind(new IPEndPoint(_from, 0));
        await server.ConnectAsync(new IPEndPoint(IPAddress.Loopback, _serverPort), _stop.Token).ConfigureAwait(false);
        await Task.WhenAll(this.PumpAsync(client, server, fromServer: false), this.PumpAsync(server, client, fromServer: true)).ConfigureAwait(false);
    }

    private async Task PumpAsync(Socket source, Socket target, bool fromServer)
    {
        byte[] buffer = new byte[65536];
        try
        {
            int read;
            while ((read = await source.ReceiveAsync(buffer.AsMemory(), _stop.Token).ConfigureAwait(false)) > 0)
            {
                if (fromServer && this.ServerDelay > TimeSpan.Zero)
                {
                    await Task.Delay(this.ServerDelay, _stop.Token).ConfigureAwait(false);
                }

                _ = await target.SendAsync(buffer.AsMemory(0, read), _stop.Token).ConfigureAwait(false);
            }

            target.Shutdown(SocketShutdown.Send);
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // Either side closed.
        }
    }
}
