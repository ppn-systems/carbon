// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;

namespace Carbon.Application.World.Players.Entry;

/// <summary>Tells the world's observer that a player joined (ADR-069). Called outside the world lock.</summary>
internal sealed class EntryAnnouncement(
    DerivedStats derived,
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
                PlayerLevel: (ushort)derived.Config.StagePower.GetEquivalentStage(power));
            heard.OnWorldEvent(in joined);
        }
    }
}
