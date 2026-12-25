// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Infrastructure.Configuration;

/// <summary>Where the server listens. A value left <see langword="null"/> is the one of the network's own section.</summary>
public sealed record ListenerSettings
{
    /// <summary>Gets the TCP port, else <c>[NetworkSocket] Port</c>.</summary>
    public ushort? TcpPort { get; init; }

    /// <summary>Gets the authenticated UDP (NDP) port.</summary>
    public required ushort UdpPort { get; init; }

    /// <summary>Gets a value indicating whether the WebSocket listener is on.</summary>
    public bool WebSocketEnabled { get; init; } = true;

    /// <summary>Gets the WebSocket host, else <c>[NetworkWebSocket] Host</c>.</summary>
    public string? WebSocketHost { get; init; }

    /// <summary>Gets the WebSocket port, else <c>[NetworkWebSocket] Port</c>; 0 is no listener.</summary>
    public ushort? WebSocketPort { get; init; }

    /// <summary>Gets the WebSocket path, else <c>[NetworkWebSocket] Path</c>.</summary>
    public string? WebSocketPath { get; init; }

    /// <summary>Gets a value indicating whether a WebSocket listener is bound at all.</summary>
    public bool ListensOnWebSocket => this.WebSocketEnabled && this.WebSocketPort != 0;
}
