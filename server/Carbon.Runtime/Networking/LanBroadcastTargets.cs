// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Carbon.Contracts.Common.Discovery;
using Carbon.Primitives.Net;

namespace Carbon.Runtime.Networking;

/// <summary>
/// Where the calls of an open world go (ADR-203 D10): the broadcast address of every network this machine is on that the
/// door would admit. A network with a public address is never called, and one without broadcast (Tailscale) has none.
/// </summary>
internal static class LanBroadcastTargets
{
    /// <summary>
    /// Gets the one endpoint that stands for <paramref name="callTo"/>, when it names this machine; otherwise nothing, so
    /// that no word of a launch sends a call anywhere else.
    /// </summary>
    public static IReadOnlyList<IPEndPoint> Own(string callTo) =>
        IPEndPoint.TryParse(callTo, out IPEndPoint? target) && target.Port != 0 && IPAddress.IsLoopback(target.Address) ? [target] : [];

    public static IReadOnlyList<IPEndPoint> Read()
    {
        List<(IPAddress Address, IPAddress Mask)> own = [];
        try
        {
            foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus is OperationalStatus.Down || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                foreach (UnicastIPAddressInformation unicast in adapter.GetIPProperties().UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily == AddressFamily.InterNetwork)
                    {
                        own.Add((unicast.Address, unicast.IPv4Mask));
                    }
                }
            }
        }
        catch (NetworkInformationException)
        {
            // No network is called; the caller says so once.
        }

        return Pick(own);
    }

    /// <summary>The broadcast addresses of the IPv4 networks in <paramref name="own"/> that may be called.</summary>
    internal static List<IPEndPoint> Pick(IEnumerable<(IPAddress Address, IPAddress Mask)> own)
    {
        List<IPEndPoint> targets = [];
        foreach ((IPAddress address, IPAddress mask) in own)
        {
            byte[] bytes = address.GetAddressBytes();
            byte[] bits = mask.GetAddressBytes();
            if (bytes is not [_, _, _, _] or [169, 254, ..] || bits is [0, 0, 0, 0] or [255, 255, 255, 254 or 255]
                || AddressOriginRule.Of(address) is AddressOrigin.ThisMachine or AddressOrigin.Elsewhere or AddressOrigin.Unreadable)
            {
                continue;
            }

            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] |= (byte)~bits[i];
            }

            IPEndPoint target = new(new IPAddress(bytes), LanCall.ListenPort);
            if (!targets.Contains(target))
            {
                targets.Add(target);
            }
        }

        return targets;
    }
}
