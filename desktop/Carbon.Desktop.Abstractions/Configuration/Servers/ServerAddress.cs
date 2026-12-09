// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Net;

namespace Carbon.Desktop.Abstractions.Configuration.Servers;

/// <summary>
/// Parsed multiplayer server address (<c>host</c>, <c>host:port</c>, <c>[ipv6]:port</c>, or bare IPv6)
/// defaulting to port <see cref="DefaultPort"/> (ADR-064).
/// </summary>
public readonly record struct ServerAddress(string Host, ushort Port)
{
    /// <summary>Default Carbon game server TCP port.</summary>
    public const ushort DefaultPort = 57207;

    /// <summary>Parses a user-entered server address into a validated host and non-zero port.</summary>
    /// <param name="raw">Raw input text such as <c>play.example.com</c>, <c>127.0.0.1:57208</c>, or <c>[::1]:57207</c>.</param>
    /// <param name="address">Parsed server address on success, otherwise <see langword="default"/>.</param>
    /// <returns><see langword="true"/> when <paramref name="raw"/> represents a valid non-empty host and port.</returns>
    public static bool TryParse(string? raw, out ServerAddress address)
    {
        address = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        ReadOnlySpan<char> trimmed = raw.AsSpan().Trim();
        for (int i = 0; i < trimmed.Length; i++)
        {
            if (char.IsWhiteSpace(trimmed[i]))
            {
                return false;
            }
        }

        if (trimmed[0] == '[')
        {
            int closeBracket = trimmed.IndexOf(']');
            if (closeBracket <= 1)
            {
                return false;
            }

            ReadOnlySpan<char> innerHost = trimmed[1..closeBracket];
            ReadOnlySpan<char> remainder = trimmed[(closeBracket + 1)..];
            ushort bracketPort = DefaultPort;
            if (!remainder.IsEmpty)
            {
                if (remainder[0] != ':' || remainder.Length == 1 ||
                    !ushort.TryParse(remainder[1..], NumberStyles.Integer, CultureInfo.InvariantCulture, out bracketPort) ||
                    bracketPort == 0)
                {
                    return false;
                }
            }

            address = new ServerAddress(innerHost.ToString(), bracketPort);
            return true;
        }

        int firstColon = trimmed.IndexOf(':');
        if (firstColon > 0)
        {
            int lastColon = trimmed.LastIndexOf(':');
            if (firstColon == lastColon)
            {
                if (!ushort.TryParse(trimmed[(lastColon + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort parsedPort) ||
                    parsedPort == 0)
                {
                    return false;
                }

                ReadOnlySpan<char> parsedHost = trimmed[..lastColon].Trim();
                if (parsedHost.IsEmpty)
                {
                    return false;
                }

                address = new ServerAddress(parsedHost.ToString(), parsedPort);
                return true;
            }

            if (IPAddress.TryParse(trimmed, out _))
            {
                address = new ServerAddress(trimmed.ToString(), DefaultPort);
                return true;
            }

            return false;
        }

        if (firstColon == 0)
        {
            if (IPAddress.TryParse(trimmed, out _))
            {
                address = new ServerAddress(trimmed.ToString(), DefaultPort);
                return true;
            }

            return false;
        }

        address = new ServerAddress(trimmed.ToString(), DefaultPort);
        return true;
    }
}
