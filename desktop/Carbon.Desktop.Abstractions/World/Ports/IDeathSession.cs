// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Death;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>The character's own death and the way back.</summary>
public interface IDeathSession
{
    /// <summary>
    /// Gets the death that holds the character, or <see langword="null"/> while they live and while they look on.
    /// </summary>
    DeathView? View { get; }

    /// <summary>Gets whether a respawn was asked for and not yet answered.</summary>
    bool IsRespawnPending { get; }

    /// <summary>Asks to respawn.</summary>
    /// <param name="mode">Where and at what price.</param>
    /// <returns><see langword="false"/> when the request could not be sent.</returns>
    bool TryRequestRespawn(RespawnMode mode = RespawnMode.Sanctuary);

    /// <summary>Gets whether the character's one life ended and the player looks on at the world (ADR-202).</summary>
    bool IsLookingOn { get; }

    /// <summary>Gets the day the character's one life ended on; 0 while it has not.</summary>
    int EndedOnDay { get; }

    /// <summary>Closes the last death screen to look on at the world.</summary>
    /// <returns><see langword="false"/> when the death held is not one that ended a life.</returns>
    bool LookOn();
}
