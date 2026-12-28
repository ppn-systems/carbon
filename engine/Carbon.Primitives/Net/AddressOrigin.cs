// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Primitives.Net;

/// <summary>Where a network address comes from, as far as a world that opens to friends cares (ADR-203 D2).</summary>
public enum AddressOrigin
{
    /// <summary>No address could be read; nobody is let in on it.</summary>
    Unreadable = 0,

    /// <summary>The machine itself.</summary>
    ThisMachine = 1,

    /// <summary>A private or link-local network, the home network.</summary>
    LocalNetwork = 2,

    /// <summary>The range Tailscale gives out, <c>100.64.0.0/10</c>.</summary>
    Tailscale = 3,

    /// <summary>The range Radmin VPN gives out, <c>26.0.0.0/8</c>.</summary>
    Radmin = 4,

    /// <summary>The ranges Hamachi gives out, <c>25.0.0.0/8</c> and <c>2620:9b::/96</c>.</summary>
    Hamachi = 5,

    /// <summary>Anywhere else.</summary>
    Elsewhere = 6,
}
