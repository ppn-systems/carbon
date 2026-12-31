// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Carbon.Desktop.Abstractions.Singleplayer.Lan;
using Carbon.Primitives.Net;

namespace Carbon.Desktop.Networking.Singleplayer;

/// <summary>Which addresses of this machine a guest may be given (ADR-203 D6).</summary>
internal static class LanAddressBook
{
    private const int MaxShown = 4;

    public static IReadOnlyList<LanAddress> Read()
    {
        List<IPAddress> own = [];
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
                    own.Add(unicast.Address);
                }
            }
        }
        catch (NetworkInformationException)
        {
            // Nothing to show; the menu says so.
        }

        return Pick(own);
    }

    /// <summary>
    /// The IPv4 addresses a guest the host admits could connect to, the usual home network first. A home network's own
    /// 169.254 addresses are left out: they stand for an adapter that found no network.
    /// </summary>
    internal static List<LanAddress> Pick(IEnumerable<IPAddress> own)
    {
        List<LanAddress> picked = [];
        foreach (IPAddress address in own)
        {
            if (address.AddressFamily != AddressFamily.InterNetwork || address.GetAddressBytes() is [169, 254, ..])
            {
                continue;
            }

            AddressOrigin origin = AddressOriginRule.Of(address);
            if (origin is AddressOrigin.LocalNetwork or AddressOrigin.Tailscale or AddressOrigin.Radmin or AddressOrigin.Hamachi)
            {
                picked.Add(new LanAddress(origin, address.ToString()));
            }
        }

        picked.Sort(static (a, b) => a.Origin != b.Origin ? a.Origin.CompareTo(b.Origin) : string.CompareOrdinal(a.Host, b.Host));
        return picked.Count > MaxShown ? picked.GetRange(0, MaxShown) : picked;
    }
}
