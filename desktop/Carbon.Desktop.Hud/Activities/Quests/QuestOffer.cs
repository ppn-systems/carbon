// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Activities.Quests;

/// <summary>What the player can do about the current quest where they stand, by the rules the server holds them to.</summary>
internal static class QuestOffer
{
    public static bool CanTurnIn(IWorldTerrainView terrain, IQuestSession quests, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(quests);
        return TurnIn(terrain, quests, npcNetworkId) == QuestVerdict.Allowed;
    }

    /// <summary>Whether the current quest can be handed in wherever the player stands, so never one that is told to its character.</summary>
    public static bool IsReady(IQuestSession quests)
    {
        ArgumentNullException.ThrowIfNull(quests);
        CharacterQuest quest = Place(quests.View);
        return QuestChainRules.MayTurnIn(quests.Catalog, in quest, besideNpc: false) == QuestVerdict.Allowed;
    }

    public static bool CanAccept(IQuestSession quests)
    {
        ArgumentNullException.ThrowIfNull(quests);
        QuestView view = quests.View;
        CharacterQuest quest = Place(view);
        return view.Received && QuestChainRules.MayAccept(quests.Catalog, in quest) == QuestVerdict.Allowed;
    }

    public static bool CanSkip(IQuestSession quests)
    {
        ArgumentNullException.ThrowIfNull(quests);
        QuestView view = quests.View;
        CharacterQuest quest = Place(view);
        return view.Received && QuestChainRules.MaySkip(quests.Catalog, in quest) == QuestVerdict.Allowed;
    }

    /// <summary>The key of the reason the accepted quest cannot be turned in yet, or <see langword="null"/>.</summary>
    public static string? BlockedKey(IWorldTerrainView terrain, IQuestSession quests, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(quests);
        if (!quests.View.Accepted)
        {
            return null;
        }

        QuestVerdict verdict = TurnIn(terrain, quests, npcNetworkId);
        return verdict == QuestVerdict.NotBesideNpc ? "quest.talk_hint" : verdict == QuestVerdict.GoalNotMet ? "quest.need_goal" : null;
    }

    /// <summary>The archetype of the character the player talks to, or 0 when the book was opened with its key.</summary>
    public static int SpeakerOf(IWorldTerrainView terrain, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        if (npcNetworkId == 0UL)
        {
            return 0;
        }

        // Indexed: enumerating the interface would allocate an enumerator on every frame.
        IReadOnlyList<RemoteEntityView> entities = terrain.RemoteEntities;
        for (int i = 0; i < entities.Count; i++)
        {
            RemoteEntityView entity = entities[i];
            if (entity.NetworkId == npcNetworkId)
            {
                return entity.ArchetypeId;
            }
        }

        return 0;
    }

    private static QuestVerdict TurnIn(IWorldTerrainView terrain, IQuestSession quests, ulong npcNetworkId)
    {
        CharacterQuest quest = Place(quests.View);
        int speaker = SpeakerOf(terrain, npcNetworkId);
        bool besideNpc = speaker != 0 && quests.IsGoalNpc((ushort)speaker);
        return QuestChainRules.MayTurnIn(quests.Catalog, in quest, besideNpc);
    }

    // The server's last status as the place in the chain it describes.
    private static CharacterQuest Place(QuestView view) => new(view.Completed, view.Accepted, view.Progress, !view.Tracked);
}
