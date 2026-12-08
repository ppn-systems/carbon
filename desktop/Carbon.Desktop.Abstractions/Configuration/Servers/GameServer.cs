// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Configuration.Servers;

/// <summary>A server the player can pick on the Server screen (ADR-037, ADR-064).</summary>
/// <param name="Id">Stable id from <c>servers.ini</c>, user server id, or <see cref="ServerDirectory.CustomId"/>.</param>
/// <param name="Name">Display name; empty for a custom server, which the UI names in the player's language.</param>
/// <param name="Host">Host name or address.</param>
/// <param name="Port">Port.</param>
/// <param name="IsUserAdded">Whether this server was added by the player in <c>user_servers.ini</c>.</param>
public sealed record GameServer(string Id, string Name, string Host, ushort Port, bool IsUserAdded = false)
{
    /// <summary>Gets a value indicating whether this is a developer-typed address rather than a listed server.</summary>
    public bool IsCustom => this.Id == ServerDirectory.CustomId;

    /// <summary>Returns whether this server is at <paramref name="host"/>:<paramref name="port"/>.</summary>
    /// <param name="host">Host to compare (case-insensitive).</param>
    /// <param name="port">Port to compare.</param>
    /// <returns><see langword="true"/> on a match.</returns>
    public bool IsAt(string host, ushort port) =>
        this.Port == port && string.Equals(this.Host, host, System.StringComparison.OrdinalIgnoreCase);
}
