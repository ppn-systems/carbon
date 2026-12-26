// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>One connection through a <see cref="LoopbackRelay"/>: the client's socket, the server's, and what passes between.</summary>
internal sealed class RelayedLink : IDisposable
{
    private readonly Socket _client;
    private readonly Socket _server;
    private readonly Func<TimeSpan> _serverDelay;
    private readonly CancellationToken _stop;
    private volatile bool _silent;

    private RelayedLink(Socket client, IPAddress from, Func<TimeSpan> serverDelay, CancellationToken stop)
    {
        _client = client;
        _server = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        _server.Bind(new IPEndPoint(from, 0));
        _serverDelay = serverDelay;
        _stop = stop;
    }

    public static async Task<RelayedLink> OpenAsync(
        Socket client, IPAddress from, ushort serverPort, Func<TimeSpan> serverDelay, CancellationToken stop)
    {
        RelayedLink link = new(client, from, serverDelay, stop);
        await link._server.ConnectAsync(new IPEndPoint(IPAddress.Loopback, serverPort), stop).ConfigureAwait(false);
        return link;
    }

    public async Task PumpAsync()
    {
        await Task.WhenAll(this.PumpAsync(_client, _server, fromServer: false), this.PumpAsync(_server, _client, fromServer: true)).ConfigureAwait(false);
        if (!_silent)
        {
            this.Dispose();
        }
    }

    public void Cut()
    {
        Abort(_client);
        Abort(_server);
    }

    public void Silence() => _silent = true;

    public void CutClientSide()
    {
        _silent = true;
        Abort(_client);
    }

    public void Dispose()
    {
        _client.Dispose();
        _server.Dispose();
    }

    // A reset, as a line that is gone gives: no orderly close that a side could take for a goodbye.
    private static void Abort(Socket socket)
    {
        try
        {
            socket.LingerState = new LingerOption(true, 0);
            socket.Dispose();
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
        {
            // Closed already.
        }
    }

    private async Task PumpAsync(Socket source, Socket target, bool fromServer)
    {
        byte[] buffer = new byte[65536];
        try
        {
            int read;
            while ((read = await source.ReceiveAsync(buffer.AsMemory(), _stop).ConfigureAwait(false)) > 0)
            {
                TimeSpan delay = fromServer ? _serverDelay() : TimeSpan.Zero;
                if (delay > TimeSpan.Zero)
                {
                    await Task.Delay(delay, _stop).ConfigureAwait(false);
                }

                // A silent link reads what comes, so that neither side is held up, and passes none of it on.
                if (!_silent)
                {
                    _ = await target.SendAsync(buffer.AsMemory(0, read), _stop).ConfigureAwait(false);
                }
            }

            if (!_silent)
            {
                target.Shutdown(SocketShutdown.Send);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // Either side closed.
        }
    }
}
