// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Carbon.Desktop.Networking.Singleplayer;

/// <summary>
/// Allocates ephemeral loopback TCP/UDP port pairs and checks active local TCP listeners (ADR-064).
/// </summary>
internal static class LoopbackPortAllocator
{
    internal static (ushort TcpPort, ushort UdpPort) AllocatePortPair(ushort preferred = 0)
    {
        bool useIPv6 = Socket.OSSupportsIPv6;
        AddressFamily family = useIPv6 ? AddressFamily.InterNetworkV6 : AddressFamily.InterNetwork;
        IPAddress bindAddress = useIPv6 ? IPAddress.IPv6Any : IPAddress.Any;

        if (preferred != 0 && IsFree(preferred, family, bindAddress, useIPv6))
        {
            return (preferred, (ushort)(preferred + 1));
        }

        for (int attempt = 0; attempt < 64; attempt++)
        {
            using Socket tcpSocket = CreateProbeSocket(family, SocketType.Stream, ProtocolType.Tcp, useIPv6);
            tcpSocket.Bind(new IPEndPoint(bindAddress, 0));
            tcpSocket.Listen(1);
            int candidate = ((IPEndPoint)tcpSocket.LocalEndPoint!).Port;
            if (candidate is <= 0 or >= 65535)
            {
                continue;
            }

            ushort tcpPort = (ushort)candidate;
            ushort udpPort = (ushort)(candidate + 1);
            try
            {
                using Socket udpSocket = CreateProbeSocket(family, SocketType.Dgram, ProtocolType.Udp, useIPv6);
                udpSocket.Bind(new IPEndPoint(bindAddress, udpPort));
                return (tcpPort, udpPort);
            }
            catch (SocketException)
            {
                // Adjacent UDP port was busy or excluded on this stack; pick another ephemeral TCP port.
            }
        }

        throw new InvalidOperationException("Unable to allocate a dual-stack port pair for local host.");
    }

    private static bool IsFree(ushort tcpPort, AddressFamily family, IPAddress bindAddress, bool dualMode)
    {
        try
        {
            using Socket tcp = CreateProbeSocket(family, SocketType.Stream, ProtocolType.Tcp, dualMode);
            tcp.Bind(new IPEndPoint(bindAddress, tcpPort));
            tcp.Listen(1);
            using Socket udp = CreateProbeSocket(family, SocketType.Dgram, ProtocolType.Udp, dualMode);
            udp.Bind(new IPEndPoint(bindAddress, tcpPort + 1));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static Socket CreateProbeSocket(
        AddressFamily family,
        SocketType socketType,
        ProtocolType protocolType,
        bool dualMode)
    {
        Socket socket = new(family, socketType, protocolType);
        if (dualMode)
        {
            socket.DualMode = true;
        }

        return socket;
    }

    internal static bool IsTcpPortListening(ushort port)
    {
        IPEndPoint[] endpoints = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
        for (int i = 0; i < endpoints.Length; i++)
        {
            if (endpoints[i].Port == port)
            {
                return true;
            }
        }

        return false;
    }
}
