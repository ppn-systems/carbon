// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Abstractions.Connection;

/// <summary>
/// Shared read-only transport and connection status contract inherited by both
/// authentication (<see cref="Identity.IAuthenticationGateway"/>) and world query (<see cref="World.Ports.IWorldReadModel"/>) ports.
/// </summary>
public interface IConnectionStatus
{
    /// <summary>Gets a value indicating whether the reliable TCP control channel is connected.</summary>
    bool IsConnected { get; }

    /// <summary>Gets the player-facing link state of the session, including a refused reconnect sign-in.</summary>
    SessionLinkState LinkState { get; }
}
