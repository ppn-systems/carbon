// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Net;
using System.Net.Sockets;

namespace Carbon.Host.Networking;

/// <summary>A port the server listens on, and the setting that changes it.</summary>
internal sealed record ListenerPort(SocketType Type, ushort Port, string Setting)
{
    /// <summary>
    /// Whether another socket holds the port. A failed bind does not say which listener it was, and the network app has
    /// closed its own listeners by the time it throws, so each port is tried once more.
    /// </summary>
    public bool IsTaken()
    {
        bool dual = Socket.OSSupportsIPv6;
        using Socket socket = new(
            dual ? AddressFamily.InterNetworkV6 : AddressFamily.InterNetwork,
            this.Type,
            this.Type == SocketType.Stream ? ProtocolType.Tcp : ProtocolType.Udp);
        if (dual)
        {
            socket.DualMode = true;
        }

        try
        {
            socket.Bind(new IPEndPoint(dual ? IPAddress.IPv6Any : IPAddress.Any, this.Port));
            return false;
        }
        catch (SocketException refused) when (refused.SocketErrorCode == SocketError.AddressAlreadyInUse)
        {
            return true;
        }
    }
}
