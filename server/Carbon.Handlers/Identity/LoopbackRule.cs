// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Net;

namespace Carbon.Handlers.Identity;

/// <summary>Whether a server may take a sign-in from an address: a singleplayer world takes only its own machine (ADR-064).</summary>
/// <param name="loopbackOnly">Whether this is a singleplayer world.</param>
public sealed class LoopbackRule(bool loopbackOnly)
{
    /// <summary>Gets whether only the local machine signs in.</summary>
    public bool IsLoopbackOnly => loopbackOnly;

    /// <summary>Gets whether a sign-in from <paramref name="address"/> is refused.</summary>
    public bool Refuses(string? address) => loopbackOnly && !IsLoopbackAddress(address);

    internal static bool IsLoopbackAddress(string? rawAddress)
    {
        if (string.IsNullOrWhiteSpace(rawAddress))
        {
            return false;
        }

        ReadOnlySpan<char> trimmed = rawAddress.AsSpan().Trim();
        if (trimmed.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (trimmed.Length > 2 && trimmed[0] == '[' && trimmed[^1] == ']')
        {
            trimmed = trimmed[1..^1];
        }

        int zoneIndex = trimmed.IndexOf('%');
        if (zoneIndex > 0)
        {
            trimmed = trimmed[..zoneIndex];
        }

        return IPAddress.TryParse(trimmed, out IPAddress? ip) && IPAddress.IsLoopback(ip);
    }
}
