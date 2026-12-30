// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Carbon.Host.Lifecycle.Singleplayer;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Networking;

/// <summary>Sends calls as UDP datagrams (ADR-203 D10). A network that refuses one does not stop the others.</summary>
/// <param name="targets">Reads where to send; asked for every call, for a network may come and go.</param>
/// <param name="logger">Where it is said, once, that a call could not be sent.</param>
internal sealed class UdpLanBeaconWire(Func<IReadOnlyList<IPEndPoint>> targets, ILogger logger) : ILanBeaconWire
{
    private Socket? _socket;
    private bool _told;

    public void Send(ReadOnlySpan<byte> datagram)
    {
        IReadOnlyList<IPEndPoint> found = targets();
        if (found.Count == 0)
        {
            this.Tell("there is no network to call on");
            return;
        }

        try
        {
            // Never waits: the door is shut under the same lock the calls are sent under.
            _socket ??= new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { EnableBroadcast = true, Blocking = false };
        }
        catch (SocketException ex)
        {
            this.Tell(ex.Message);
            return;
        }

        for (int i = 0; i < found.Count; i++)
        {
            try
            {
                _ = _socket.SendTo(datagram, SocketFlags.None, found[i]);
            }
            catch (SocketException ex)
            {
                this.Tell(ex.Message);
            }
        }
    }

    public void Dispose()
    {
        _socket?.Dispose();
        _socket = null;
    }

    private void Tell(string why)
    {
        if (!_told)
        {
            _told = true;
            logger.LogWarning("The open world cannot be called to the local network ({Why}); friends type the address.", why);
        }
    }
}
