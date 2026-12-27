// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Death;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>The character's own death and the way back.</summary>
public interface IDeathSession
{
    /// <summary>Gets the death that holds the character, or <see langword="null"/> while they live.</summary>
    DeathView? View { get; }

    /// <summary>Gets whether a respawn was asked for and not yet answered.</summary>
    bool IsRespawnPending { get; }

    /// <summary>Asks to respawn.</summary>
    /// <param name="mode">Where and at what price.</param>
    /// <returns><see langword="false"/> when the request could not be sent.</returns>
    bool TryRequestRespawn(RespawnMode mode = RespawnMode.Sanctuary);
}
