// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>What the player can do about the current quest where they stand.</summary>
internal static class QuestOffer
{
    public static bool CanTurnIn(IWorldReadModel world, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(world);
        QuestView view = world.Quest;
        if (!view.Accepted || view.Completed >= world.Quests.Count)
        {
            return false;
        }

        QuestDefinition quest = world.Quests[view.Completed];
        return quest.Kind == QuestGoalKind.Talk ? npcNetworkId != 0UL : view.Progress >= quest.Count;
    }

    public static bool CanAccept(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        QuestView view = world.Quest;
        return view.Received && !view.Accepted && view.Completed < world.Quests.Count;
    }

    public static bool CanSkip(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        QuestView view = world.Quest;
        return view.Received && view.Completed < world.Quests.Count && world.Quests[view.Completed].CanSkip;
    }

    /// <summary>The key of the reason the accepted quest cannot be turned in yet, or <see langword="null"/>.</summary>
    public static string? BlockedKey(IWorldReadModel world, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!world.Quest.Accepted || CanTurnIn(world, npcNetworkId))
        {
            return null;
        }

        return world.Quests[world.Quest.Completed].Kind == QuestGoalKind.Talk ? "quest.talk_hint" : "quest.need_goal";
    }
}
