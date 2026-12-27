// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Testing;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// The server's side of the bag request, one line at a time: a test says when each line of the list is sent, so the
/// pushes can be put before, between and after them. It speaks the wire's frames: a 16-bit length that counts itself.
/// </summary>
internal sealed class ScriptedBagServer : IAsyncDisposable
{

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private TcpSession _tcp = null!;
    private Socket _socket = null!;
    private ushort _sequence;

    /// <summary>Gets the client's end of the connection.</summary>
    public TcpSession Client => _tcp;

    public static async Task<ScriptedBagServer> StartAsync()
    {
        ScriptedBagServer server = new();
        server._listener.Start();
        ushort port = (ushort)((IPEndPoint)server._listener.LocalEndpoint).Port;
        server._tcp = new TcpSession(new TransportOptions { Address = "127.0.0.1", Port = port }, null);
        await server._tcp.ConnectAsync("127.0.0.1", port, CancellationToken.None).ConfigureAwait(false);
        server._socket = await server._listener.AcceptSocketAsync().ConfigureAwait(false);
        return server;
    }

    /// <summary>Waits for the client to ask for its bag.</summary>
    public async Task ReadRequestAsync()
    {
        using CancellationTokenSource limit = new(Eventually.Limit);
        byte[] length = await this.ReadAsync(sizeof(ushort), limit.Token).ConfigureAwait(false);
        byte[] payload = await this.ReadAsync(BinaryPrimitives.ReadUInt16LittleEndian(length) - sizeof(ushort), limit.Token)
            .ConfigureAwait(false);
        using ListInventory request = ListInventory.Deserialize(payload);
        _sequence = request.Header.SequenceId;
    }

    /// <summary>Sends one line of the list.</summary>
    public Task SendAsync(ushort slot, ushort itemId, int count, float durability = 0f, byte upgrade = 0, float freshness = 0f) =>
        this.SendAsync(line =>
        {
            line.Slot = new ItemSlotWire
            {
                SlotIndex = slot,
                Stack = new ItemStackWire { ItemId = itemId, Quantity = count, Durability = durability, UpgradeLevel = upgrade },
                FreshnessSeconds = freshness,
            };
        });

    /// <summary>Ends the list.</summary>
    public Task EndAsync() => this.SendAsync(static line =>
    {
        line.IsEndOfStream = true;
        line.IsTerminator = true;
    });

    public async ValueTask DisposeAsync()
    {
        _tcp.Dispose();
        _socket.Dispose();
        _listener.Dispose();
        await Task.CompletedTask.ConfigureAwait(false);
    }

    private async Task SendAsync(Action<ListInventoryReply> fill)
    {
        byte[] frame;
        using (PacketScope<ListInventoryReply> lease = PacketFactory<ListInventoryReply>.Acquire())
        {
            fill(lease.Value);
            lease.Value.Header = lease.Value.Header with { SequenceId = _sequence };
            byte[] payload = lease.Value.Serialize();
            frame = new byte[sizeof(ushort) + payload.Length];
            BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)frame.Length);
            payload.CopyTo(frame, sizeof(ushort));
        }

        _ = await _socket.SendAsync(frame, SocketFlags.None).ConfigureAwait(false);
    }

    private async Task<byte[]> ReadAsync(int count, CancellationToken ct)
    {
        byte[] bytes = new byte[count];
        for (int read = 0; read < count;)
        {
            int got = await _socket.ReceiveAsync(bytes.AsMemory(read), SocketFlags.None, ct).ConfigureAwait(false);
            read += got > 0 ? got : throw new InvalidOperationException("The client hung up.");
        }

        return bytes;
    }
}
