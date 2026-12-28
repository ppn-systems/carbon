// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Net;
using System.Net.Sockets;

namespace Carbon.Primitives.Net;

/// <summary>
/// Reads where an address comes from. The one rule of the host and of the menu that shows a machine's own addresses
/// (ADR-203 D2). An address it cannot read is <see cref="AddressOrigin.Unreadable"/>, never a near one.
/// </summary>
public static class AddressOriginRule
{
    /// <summary>Reads <paramref name="rawAddress"/>, which may stand in brackets or carry a zone.</summary>
    public static AddressOrigin Of(string? rawAddress)
    {
        if (string.IsNullOrWhiteSpace(rawAddress))
        {
            return AddressOrigin.Unreadable;
        }

        ReadOnlySpan<char> text = rawAddress.AsSpan().Trim();
        if (text.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            return AddressOrigin.ThisMachine;
        }

        if (text.Length > 2 && text[0] == '[' && text[^1] == ']')
        {
            text = text[1..^1];
        }

        int zone = text.IndexOf('%');
        if (zone > 0)
        {
            text = text[..zone];
        }

        // The parser also takes short forms ("10.1", "167772161"); only the four numbers one writes are read.
        if (!IPAddress.TryParse(text, out IPAddress? address) ||
            (address.AddressFamily == AddressFamily.InterNetwork && text.Count('.') != 3))
        {
            return AddressOrigin.Unreadable;
        }

        return Of(address);
    }

    /// <summary>Reads <paramref name="address"/>; an IPv4 address mapped into IPv6 is read as the IPv4 one.</summary>
    public static AddressOrigin Of(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address))
        {
            return AddressOrigin.ThisMachine;
        }

        Span<byte> bytes = stackalloc byte[16];
        if (!address.TryWriteBytes(bytes, out int length))
        {
            return AddressOrigin.Unreadable;
        }

        return length == 4 ? OfIPv4(bytes[0], bytes[1]) : OfIPv6(bytes);
    }

    private static AddressOrigin OfIPv4(byte first, byte second) => first switch
    {
        10 => AddressOrigin.LocalNetwork,
        172 when second is >= 16 and <= 31 => AddressOrigin.LocalNetwork,
        192 when second == 168 => AddressOrigin.LocalNetwork,
        169 when second == 254 => AddressOrigin.LocalNetwork,
        100 when second is >= 64 and <= 127 => AddressOrigin.Tailscale,
        26 => AddressOrigin.Radmin,
        25 => AddressOrigin.Hamachi,
        _ => AddressOrigin.Elsewhere,
    };

    private static AddressOrigin OfIPv6(ReadOnlySpan<byte> bytes)
    {
        // Unique local, fc00::/7 (Tailscale's and Radmin's IPv6 lie in it), and link-local, fe80::/10.
        if ((bytes[0] & 0xFE) == 0xFC || (bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80))
        {
            return AddressOrigin.LocalNetwork;
        }

        // Hamachi's 2620:9b::/96.
        return bytes[0] == 0x26 && bytes[1] == 0x20 && bytes[2] == 0x00 && bytes[3] == 0x9B && bytes[4..12].IndexOfAnyExcept((byte)0) < 0
            ? AddressOrigin.Hamachi
            : AddressOrigin.Elsewhere;
    }
}
