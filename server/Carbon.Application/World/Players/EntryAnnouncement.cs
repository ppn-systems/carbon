// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Application.World.Progression;

namespace Carbon.Application.World.Players;

/// <summary>Tells the world's observer that a player joined (ADR-069). Called outside the world lock.</summary>
internal sealed class EntryAnnouncement(
    CharacterProgressionService progression,
    Func<IWorldLifecycleObserver?> observer,
    string worldId)
{
    /// <summary>Announces one entry.</summary>
    public void Announce(ulong connectionId, string name, ulong power, bool isNight, bool isBloodMoon)
    {
        if (observer() is { } heard)
        {
            WorldLifecycleEvent joined = new(
                WorldLifecycleEventKind.PlayerJoined,
                worldId,
                IsNight: isNight,
                IsBloodMoon: isBloodMoon,
                PlayerConnectionId: connectionId,
                PlayerName: name,
                PlayerLevel: (ushort)progression.Config.StagePower.GetEquivalentStage(power));
            heard.OnWorldEvent(in joined);
        }
    }
}
