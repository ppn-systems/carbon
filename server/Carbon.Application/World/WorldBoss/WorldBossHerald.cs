// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Application.World.Entropy;
using Carbon.Contracts.Social.Notices;
using Carbon.Creatures.Definitions;
using Carbon.Economy.WorldBoss;
using Carbon.Maps.Data;

namespace Carbon.Application.World.WorldBoss;

/// <summary>
/// Chooses the species of a turn and says it: the fight takes it and every world hears where and when. A scheduled turn and a
/// called one differ only in how the species is drawn (ADR-201). Call under the world lock.
/// </summary>
internal sealed class WorldBossHerald(
    WorldBossFight fight, WorldBossAnnouncements announcements, GameplayEntropy entropy, MonsterCatalog creatureCatalog, float tileSize)
{
    /// <summary>Gets the species of the scheduled turn <paramref name="slot"/>, never the one shown last.</summary>
    public string Scheduled(WorldBossDocument settings, long slot)
    {
        int count = settings.Species.Count;
        int pick = WorldBossRules.PickSpecies(entropy.WorldBossKey, slot, count);
        return settings.Species[WorldBossRules.AfterPrevious(pick, this.IndexOfLast(settings), count)].Monster;
    }

    /// <summary>Gets the species of a boss called to appear at <paramref name="appearUnix"/>, never the one shown last.</summary>
    public string Called(WorldBossDocument settings, long appearUnix) =>
        settings.Species[WorldBossRules.PickCalled(entropy.WorldBossKey, appearUnix, this.IndexOfLast(settings), settings.Species.Count)].Monster;

    /// <summary>A line about a horn for the player who blew it.</summary>
    public void Tell(ulong connectionId, SystemNoticeKind kind, params string[] args) => announcements.Tell(connectionId, kind, args);

    /// <summary>
    /// Announces <paramref name="monster"/> at <paramref name="spot"/> for <paramref name="appearUnix"/>; false when the game
    /// has no such creature.
    /// </summary>
    public bool TryAnnounce(string monster, Vector2 spot, long appearUnix, long now)
    {
        if (!creatureCatalog.TryGetIndex(monster, out ushort index))
        {
            return false;
        }

        // The id, never the place in the list: the list may be reloaded before the turn is over.
        fight.Announce(monster, creatureCatalog.GetDefinition(index).ArchetypeId, spot, appearUnix);
        announcements.Add(
            SystemNoticeKind.WorldBossAnnounced,
            [
                monster,
                TileSpace.TileOf(spot.X, tileSize).ToString(CultureInfo.InvariantCulture),
                TileSpace.TileOf(spot.Y, tileSize).ToString(CultureInfo.InvariantCulture),
                Math.Max(1L, (appearUnix - now + 59L) / 60L).ToString(CultureInfo.InvariantCulture),
            ]);
        return true;
    }

    private int IndexOfLast(WorldBossDocument settings)
    {
        for (int i = 0; i < settings.Species.Count; i++)
        {
            if (string.Equals(settings.Species[i].Monster, fight.Monster, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
