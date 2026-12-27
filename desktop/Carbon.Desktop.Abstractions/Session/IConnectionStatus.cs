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

    /// <summary>Gets the player-facing link state of the session, including a refused reconnect sign-in.</summary>
    SessionLinkState LinkState { get; }

    /// <summary>Gets the round trip to the server.</summary>
    PingReading Ping { get; }

    /// <summary>A frame's step of the ping measure, in the menus as in the world; it asks only when it is time.</summary>
    void MeasurePing();
}
