// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using System.Globalization;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Players;
using Carbon.Creatures;

namespace Carbon.Application.World.Combat.Kills;

/// <summary>The event that tells the world's observers of a kill. Nothing is built while nobody observes.</summary>
internal sealed class KillAnnouncement(
    WorldLifecycleEventBuffer lifecycleEvents,
    Late<IWorldLifecycleObserver> observer,
    DerivedStats derived,
    CreatureSystems creatures,
    WorldEnvironmentState environment,
    FrozenDictionary<ushort, string> monsterIdByArchetype,
    string worldId)
{
    /// <summary>Queues the kill of a monster of <paramref name="archetypeId"/> by <paramref name="killer"/>.</summary>
    public void AnnounceLocked(PlayerState killer, ushort archetypeId)
    {
        if (observer.OrNull is null)
        {
            return;
        }

        string monsterId = monsterIdByArchetype.TryGetValue(archetypeId, out string? id)
            ? id
            : archetypeId.ToString(CultureInfo.InvariantCulture);
        lifecycleEvents.Enqueue(new WorldLifecycleEvent(
            WorldLifecycleEventKind.MonsterKilled,
            worldId,
            IsNight: creatures.Spawner.IsNight,
            IsBloodMoon: environment.IsBloodMoon,
            PlayerConnectionId: killer.Session.ConnectionId,
            PlayerName: killer.SourceCharacter.Name,
            PlayerLevel: (ushort)derived.Config.StagePower.GetEquivalentStage(killer.Power),
            MonsterId: monsterId));
    }
}
