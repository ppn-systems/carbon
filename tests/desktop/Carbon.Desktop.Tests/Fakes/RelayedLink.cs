// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>One connection through a <see cref="LoopbackRelay"/>: the client's socket, the server's, and what passes between.</summary>
internal sealed class RelayedLink : IDisposable
{
    private readonly Socket _client;
    private readonly Socket _server;
    private readonly Func<CancellationToken, Task> _holdServer;
    private readonly CancellationToken _stop;
    private volatile bool _silent;

    private RelayedLink(Socket client, IPAddress from, Func<CancellationToken, Task> holdServer, CancellationToken stop)
    {
        _client = client;
        _server = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        _server.Bind(new IPEndPoint(from, 0));
        _holdServer = holdServer;
        _stop = stop;
    }

    public static async Task<RelayedLink> OpenAsync(
        Socket client, IPAddress from, ushort serverPort, Func<CancellationToken, Task> holdServer, CancellationToken stop)
    {
        RelayedLink link = new(client, from, holdServer, stop);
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

    // The server's chunks are read as they come and passed on by a second loop, so that each is late by what it waits
    // from its own reading and not also by what the chunks before it waited.
    private async Task PumpAsync(Socket source, Socket target, bool fromServer)
    {
        Channel<(byte[] Bytes, Task Due)> chunks = Channel.CreateUnbounded<(byte[], Task)>();
        await Task.WhenAll(this.ReadAsync(source, chunks.Writer, fromServer), this.PassAsync(chunks.Reader, target)).ConfigureAwait(false);
    }

    private async Task ReadAsync(Socket source, ChannelWriter<(byte[] Bytes, Task Due)> chunks, bool fromServer)
    {
        byte[] buffer = new byte[65536];
        try
        {
            int read;
            while ((read = await source.ReceiveAsync(buffer.AsMemory(), _stop).ConfigureAwait(false)) > 0)
            {
                _ = chunks.TryWrite((buffer.AsSpan(0, read).ToArray(), fromServer ? _holdServer(_stop) : Task.CompletedTask));
            }

            _ = chunks.TryComplete();
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // Either side closed: what was read still passes, and no orderly close follows it.
            _ = chunks.TryComplete(ex);
        }
    }

    private async Task PassAsync(ChannelReader<(byte[] Bytes, Task Due)> chunks, Socket target)
    {
        try
        {
            await foreach ((byte[] bytes, Task due) in chunks.ReadAllAsync(_stop).ConfigureAwait(false))
            {
                await due.ConfigureAwait(false);

                // A silent link reads what comes, so that neither side is held up, and passes none of it on.
                if (!_silent)
                {
                    _ = await target.SendAsync(bytes, _stop).ConfigureAwait(false);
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
