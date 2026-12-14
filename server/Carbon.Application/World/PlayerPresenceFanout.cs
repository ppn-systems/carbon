// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;

namespace Carbon.Application.World;

/// <summary>Passes player presence to several observers in order (chat roster, ADR-058; friends and guilds, ADR-060).</summary>
/// <param name="observers">The observers.</param>
public sealed class PlayerPresenceFanout(params IPlayerPresenceObserver[] observers) : IPlayerPresenceObserver
{
    private readonly IPlayerPresenceObserver[] _observers = observers ?? throw new ArgumentNullException(nameof(observers));

    /// <inheritdoc/>
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255)
    {
        for (int i = 0; i < _observers.Length; i++)
        {
            _observers[i].OnPlayerEntered(connectionId, characterId, characterName, networkId, power, classId);
        }
    }

    /// <inheritdoc/>
    public void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power)
    {
        for (int i = 0; i < _observers.Length; i++)
        {
            _observers[i].OnPlayerLevelChanged(connectionId, characterId, power);
        }
    }

    /// <inheritdoc/>
    public void OnPlayerLeft(ulong connectionId)
    {
        for (int i = 0; i < _observers.Length; i++)
        {
            _observers[i].OnPlayerLeft(connectionId);
        }
    }
}
