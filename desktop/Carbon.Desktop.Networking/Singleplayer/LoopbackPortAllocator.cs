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
    internal static (ushort TcpPort, ushort UdpPort) AllocatePortPair()
    {
        for (int attempt = 0; attempt < 32; attempt++)
        {
            using TcpListener tcp = new(IPAddress.Loopback, 0);
            tcp.Start();
            int candidate = ((IPEndPoint)tcp.LocalEndpoint).Port;
            if (candidate is <= 0 or >= 65535)
            {
                continue;
            }

            ushort tcpPort = (ushort)candidate;
            ushort udpPort = (ushort)(candidate + 1);
            try
            {
                using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, udpPort));
                tcp.Stop();
                return (tcpPort, udpPort);
            }
            catch (SocketException)
            {
                // Adjacent UDP port was busy; pick another ephemeral TCP port.
            }
        }

        throw new InvalidOperationException("Unable to allocate a loopback port pair for local host.");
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
