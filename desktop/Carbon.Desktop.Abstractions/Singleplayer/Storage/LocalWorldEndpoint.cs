// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Singleplayer.Storage;

/// <summary>
/// Loopback endpoint and ephemeral credentials returned when starting an integrated local world host (ADR-064).
/// </summary>
/// <param name="Host">Loopback host address (<c>127.0.0.1</c>).</param>
/// <param name="TcpPort">Dynamically allocated TCP port for this world run.</param>
/// <param name="UdpPort">Dynamically allocated UDP port for this world run.</param>
/// <param name="Username">Local auto-provisioned account username (<c>local</c>).</param>
/// <param name="Secret">Ephemeral per-launch authentication secret.</param>
public sealed record LocalWorldEndpoint(string Host, ushort TcpPort, ushort UdpPort, string Username, string Secret);
