// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>Which window an NPC offers, apart from its trade, its teaching and its forge.</summary>
internal static class NpcServices
{
    /// <summary>
    /// Gets the window of the NPC, or <see cref="InteractionKind.None"/>. A talk goal wins over the NPC's own service; a
    /// quest giver has no other.
    /// </summary>
    /// <param name="capabilities">What the NPC offers.</param>
    /// <param name="isTalkGoal">Whether a quest of the player sends them to talk to it.</param>
    public static InteractionKind WindowOf(NpcCapabilities capabilities, bool isTalkGoal) =>
        isTalkGoal || (capabilities & NpcCapabilities.Quest) != 0 ? InteractionKind.Quest
        : (capabilities & NpcCapabilities.Auction) != 0 ? InteractionKind.Auction
        : (capabilities & NpcCapabilities.Tower) != 0 ? InteractionKind.Tower
        : (capabilities & NpcCapabilities.Festival) != 0 ? InteractionKind.Festival
        : (capabilities & NpcCapabilities.Rift) != 0 ? InteractionKind.Rift
        : (capabilities & NpcCapabilities.LuckyWheel) != 0 ? InteractionKind.LuckyWheel
        : InteractionKind.None;

    /// <summary>Gets whether a player at <paramref name="player"/> is near enough to click the NPC at <paramref name="npc"/>.</summary>
    public static bool IsInClickReach(Vector2 player, Vector2 npc) =>
        Vector2.DistanceSquared(player, npc) <= StationReach.NpcPx * StationReach.NpcPx;
}
