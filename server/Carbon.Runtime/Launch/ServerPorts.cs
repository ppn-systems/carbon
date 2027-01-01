// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Runtime.Launch;

/// <summary>The ports a server listens on.</summary>
/// <param name="Tcp">TCP.</param>
/// <param name="Udp">Authenticated UDP.</param>
/// <param name="WebSocket">WebSocket; 0 when it has no such listener.</param>
public readonly record struct ServerPorts(ushort Tcp, ushort Udp, ushort WebSocket);
