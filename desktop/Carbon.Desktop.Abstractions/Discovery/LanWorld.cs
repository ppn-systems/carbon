// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;

namespace Carbon.Desktop.Abstractions.Discovery;

/// <summary>A world heard calling on the local network (ADR-203 D11).</summary>
/// <param name="Name">What it calls itself; may be empty. It is a stranger's word.</param>
/// <param name="Host">The address the call came from, never one a call said.</param>
/// <param name="Port">The port the call names.</param>
/// <param name="Players">How many are in.</param>
/// <param name="Capacity">How many may be in.</param>
/// <param name="WireVersion">The wire version of that world.</param>
public sealed record LanWorld(string Name, string Host, ushort Port, int Players, int Capacity, ushort WireVersion)
{
    /// <summary>Gets whether this client speaks what that world speaks.</summary>
    public bool CanBeEntered => this.WireVersion == WireProtocol.Version;

    /// <summary>Gets whether this world is the one at <paramref name="host"/>:<paramref name="port"/>.</summary>
    public bool IsAt(string host, ushort port) => this.Port == port && string.Equals(this.Host, host, System.StringComparison.Ordinal);
}
