// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Carbon.Testing;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Maps.Chunks.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// The server's side of the way into a world. It reads every request and keeps its name in order; a test waits for the
/// ones it answers itself and answers them when it wants, so the pushes can be put before and after. A sign-out is
/// answered at once and a chunk request never, so that no background answer reaches the client between two steps; a
/// run about the zone keeps them to answer itself.
/// It speaks the wire's frames: a 16-bit length that counts itself.
/// </summary>
internal sealed class ScriptedWorldServer : IAsyncDisposable
{

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Channel<IPacket> _asked = Channel.CreateUnbounded<IPacket>();
    private readonly List<string> _received = [];
    private readonly Channel<MapChunkRequest> _chunks = Channel.CreateUnbounded<MapChunkRequest>();
    private readonly CancellationTokenSource _stop = new();
    private Socket _socket = null!;
    private Task _reading = Task.CompletedTask;

    /// <summary>Gets the client's end of the connection.</summary>
    public TcpSession Client { get; private set; } = null!;

    /// <summary>Gets or sets whether chunk requests are kept for <see cref="ExpectChunkAsync"/> instead of dropped.</summary>
    public bool KeepsChunkRequests { get; set; }

    /// <summary>Waits for the client's next chunk request.</summary>
    public async Task<MapChunkRequest> ExpectChunkAsync()
    {
        using CancellationTokenSource limit = new(Eventually.Limit);
        return await _chunks.Reader.ReadAsync(limit.Token).ConfigureAwait(false);
    }

    /// <summary>Takes the chunk requests that have arrived and were not waited for.</summary>
    public List<MapChunkRequest> TakeChunks()
    {
        List<MapChunkRequest> taken = [];
        while (_chunks.Reader.TryRead(out MapChunkRequest? asked))
        {
            taken.Add(asked);
        }

        return taken;
    }

    public static async Task<ScriptedWorldServer> StartAsync()
    {
        ScriptedWorldServer server = new();
        server._listener.Start();
        ushort port = (ushort)((IPEndPoint)server._listener.LocalEndpoint).Port;
        server.Client = new TcpSession(new TransportOptions { Address = "127.0.0.1", Port = port, KeepAliveIntervalMillis = 0 }, null);
        await server.Client.ConnectAsync("127.0.0.1", port, CancellationToken.None).ConfigureAwait(false);
        server._socket = await server._listener.AcceptSocketAsync().ConfigureAwait(false);
        server._reading = server.ReadAllAsync();
        return server;
    }

    /// <summary>Gets the names of what arrived since the last call, a run of one name counted once.</summary>
    public string TakeReceived()
    {
        lock (_received)
        {
            string all = string.Join(' ', _received);
            _received.Clear();
            return all;
        }
    }

    /// <summary>Waits for the client's next request of one kind.</summary>
    public async Task<T> ExpectAsync<T>()
        where T : class, IPacket
    {
        using CancellationTokenSource limit = new(Eventually.Limit);
        while (true)
        {
            IPacket asked = await _asked.Reader.ReadAsync(limit.Token).ConfigureAwait(false);
            if (asked is T wanted)
            {
                return wanted;
            }
        }
    }

    /// <summary>Sends one packet, numbered as the reply to <paramref name="request"/>.</summary>
    public async Task AnswerAsync<T>(IPacket request, Action<T> fill)
        where T : PacketBase<T>, IPacketStaticOpcode, new()
    {
        byte[] frame;
        using (PacketScope<T> lease = PacketFactory<T>.Acquire())
        {
            fill(lease.Value);
            lease.Value.Header = lease.Value.Header with { SequenceId = request.Header.SequenceId };
            byte[] payload = lease.Value.Serialize();
            frame = new byte[sizeof(ushort) + payload.Length];
            BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)frame.Length);
            payload.CopyTo(frame, sizeof(ushort));
        }

        _ = await _socket.SendAsync(frame, SocketFlags.None).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        _socket.Dispose();
        _listener.Dispose();
        await _reading.ConfigureAwait(false);
        this.Client.Dispose();
        _stop.Dispose();
    }

    private async Task ReadAllAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                byte[] length = await this.ReadAsync(sizeof(ushort)).ConfigureAwait(false);
                byte[] payload = await this.ReadAsync(BinaryPrimitives.ReadUInt16LittleEndian(length) - sizeof(ushort)).ConfigureAwait(false);
                await this.TakeAsync(PacketRegistry.Deserialize(payload)).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException or OperationCanceledException or InvalidOperationException)
        {
            // The test is over or the client hung up.
        }
    }

    private async Task TakeAsync(IPacket asked)
    {
        string name = asked.GetType().Name;
        if (asked is MapChunkRequest chunk)
        {
            // Sent from the pool, so their place among the others says nothing.
            if (this.KeepsChunkRequests)
            {
                await _chunks.Writer.WriteAsync(chunk).ConfigureAwait(false);
            }

            return;
        }

        lock (_received)
        {
            if (_received.Count == 0 || _received[^1] != name)
            {
                _received.Add(name);
            }
        }

        if (asked is AuthLogout)
        {
            await this.AnswerAsync<MutationResult>(asked, static result =>
            {
                result.RequestOpCode = IdentityOpCode.Logout;
                result.Status = OpStatus.Ok;
            }).ConfigureAwait(false);
        }

        await _asked.Writer.WriteAsync(asked).ConfigureAwait(false);
    }

    private async Task<byte[]> ReadAsync(int count)
    {
        byte[] bytes = new byte[count];
        for (int read = 0; read < count;)
        {
            int got = await _socket.ReceiveAsync(bytes.AsMemory(read), SocketFlags.None, _stop.Token).ConfigureAwait(false);
            read += got > 0 ? got : throw new InvalidOperationException("The client hung up.");
        }

        return bytes;
    }
}
