// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>What the player can do about the current quest where they stand, by the rules the server holds them to.</summary>
internal static class QuestOffer
{
    public static bool CanTurnIn(IWorldReadModel world, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(world);
        return TurnIn(world, npcNetworkId) == QuestVerdict.Allowed;
    }

    public static bool CanAccept(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        QuestView view = world.Quest;
        CharacterQuest quest = Place(view);
        return view.Received && QuestChainRules.MayAccept(world.Quests, in quest) == QuestVerdict.Allowed;
    }

    public static bool CanSkip(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        QuestView view = world.Quest;
        CharacterQuest quest = Place(view);
        return view.Received && QuestChainRules.MaySkip(world.Quests, in quest) == QuestVerdict.Allowed;
    }

    /// <summary>The key of the reason the accepted quest cannot be turned in yet, or <see langword="null"/>.</summary>
    public static string? BlockedKey(IWorldReadModel world, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!world.Quest.Accepted)
        {
            return null;
        }

        QuestVerdict verdict = TurnIn(world, npcNetworkId);
        return verdict == QuestVerdict.NotBesideNpc ? "quest.talk_hint" : verdict == QuestVerdict.GoalNotMet ? "quest.need_goal" : null;
    }

    private static QuestVerdict TurnIn(IWorldReadModel world, ulong npcNetworkId)
    {
        CharacterQuest quest = Place(world.Quest);
        int speaker = QuestLetter.SpeakerOf(world, npcNetworkId);
        bool besideNpc = speaker != 0 && world.IsQuestGoalNpc((ushort)speaker);
        return QuestChainRules.MayTurnIn(world.Quests, in quest, besideNpc);
    }

    // The server's last status as the place in the chain it describes.
    private static CharacterQuest Place(QuestView view) => new(view.Completed, view.Accepted, view.Progress, !view.Tracked);
}
