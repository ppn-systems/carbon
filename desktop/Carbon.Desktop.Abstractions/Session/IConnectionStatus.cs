// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Session;

/// <summary>
/// Shared read-only transport and connection status contract inherited by both
/// authentication (<see cref="Identity.IAuthenticationGateway"/>) and world query (<see cref="World.IWorldReadModel"/>) ports.
/// </summary>
public interface IConnectionStatus
{
    /// <summary>Gets a value indicating whether the reliable TCP control channel is connected.</summary>
    bool IsConnected { get; }

    /// <summary>Gets a value indicating whether the authenticated UDP fast channel is connected.</summary>
    bool IsUdpActive { get; }

    /// <summary>Gets the localized, player-facing connection state (online, reconnecting or offline); never a transport name.</summary>
    string ConnectionLabel { get; }

    /// <summary>Gets the player-facing link state behind <see cref="ConnectionLabel"/>, including a refused reconnect sign-in.</summary>
    SessionLinkState LinkState { get; }
}
