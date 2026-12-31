// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Discovery;
using Carbon.Desktop.Abstractions.Discovery;

namespace Carbon.Desktop.Networking.Singleplayer.Discovery;

/// <summary>
/// Hears the calls of open worlds on a UDP port (ADR-203 D11). The port is shared, so that two clients on one machine
/// both hear. A port that cannot be opened is said once and leaves the listener deaf.
/// </summary>
/// <param name="local">Where to listen.</param>
/// <param name="time">What the calls are timed with.</param>
public sealed class LanWorldListener(IPEndPoint local, TimeProvider time) : ILanWorldWatch
{
    private readonly LanWorldList _worlds = new(time);
    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "Atomically exchanged and disposed in StopListening, which Dispose calls.")]
    private Socket? _socket;
    private bool _told;

    /// <summary>Listens on every IPv4 network at the port calls are sent to.</summary>
    public LanWorldListener()
        : this(new IPEndPoint(IPAddress.Any, LanCall.ListenPort), TimeProvider.System)
    {
    }

    /// <inheritdoc/>
    public bool IsDeaf { get; private set; }

    /// <summary>Gets where it listens now, or <see langword="null"/> when it does not.</summary>
    internal IPEndPoint? Local => _socket?.LocalEndPoint as IPEndPoint;

    /// <inheritdoc/>
    public void Listen()
    {
        if (_socket is not null)
        {
            return;
        }

        _worlds.Clear();
        Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Bind(local);
        }
        catch (SocketException ex)
        {
            socket.Dispose();
            this.IsDeaf = true;
            if (!_told)
            {
                _told = true;
                Console.Error.WriteLine($"[Servers] Cannot listen for worlds on the local network: {ex.Message}");
            }

            return;
        }

        this.IsDeaf = false;
        _socket = socket;
        _ = Task.Run(() => this.HearAsync(socket));
    }

    /// <inheritdoc/>
    public void StopListening()
    {
        Interlocked.Exchange(ref _socket, null)?.Dispose();
        _worlds.Clear();
    }

    /// <inheritdoc/>
    public IReadOnlyList<LanWorld> Collect() => _worlds.Collect();

    /// <inheritdoc/>
    public void Dispose() => this.StopListening();

    // One byte more than a call can be, so that a longer datagram is seen to be too long.
    private async Task HearAsync(Socket socket)
    {
        byte[] buffer = new byte[LanCall.MaxBytes + 1];
        SocketAddress from = new(AddressFamily.InterNetwork);
        IPEndPoint any = new(IPAddress.Any, 0);
        CallBudget budget = new(time);
        while (ReferenceEquals(Volatile.Read(ref _socket), socket))
        {
            try
            {
                int length = await socket.ReceiveFromAsync(buffer, SocketFlags.None, from).ConfigureAwait(false);
                if (budget.TryTake()
                    && LanCallCodec.TryRead(buffer.AsSpan(0, length), out LanCall call)
                    && any.Create(from) is IPEndPoint sender
                    && ReferenceEquals(Volatile.Read(ref _socket), socket))
                {
                    _worlds.Hear(sender.Address, in call);
                }
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException ex) when (ex.SocketErrorCode is SocketError.OperationAborted or SocketError.Interrupted)
            {
                return;
            }
            catch (SocketException)
            {
                // A datagram too long for the buffer, on a system that says so; the next one is heard.
            }
        }
    }
}
