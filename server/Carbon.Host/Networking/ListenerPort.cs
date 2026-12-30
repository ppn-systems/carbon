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
        if (IsEndpointTaken(new IPEndPoint(IPAddress.Any, this.Port), this.Type, dualMode: false))
        {
            return true;
        }

        return Socket.OSSupportsIPv6 &&
            IsEndpointTaken(new IPEndPoint(IPAddress.IPv6Any, this.Port), this.Type, dualMode: true);
    }

    private static bool IsEndpointTaken(IPEndPoint endpoint, SocketType type, bool dualMode)
    {
        using Socket socket = new(
            endpoint.AddressFamily,
            type,
            type == SocketType.Stream ? ProtocolType.Tcp : ProtocolType.Udp);
        socket.ExclusiveAddressUse = true;
        if (dualMode)
        {
            socket.DualMode = true;
        }

        try
        {
            socket.Bind(endpoint);
            return false;
        }
        catch (SocketException refused) when (refused.SocketErrorCode == SocketError.AddressAlreadyInUse ||
            refused.SocketErrorCode == SocketError.AccessDenied)
        {
            return true;
        }
    }
}
