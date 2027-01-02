// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;

namespace Carbon.Progression.Quests;

/// <summary>The rules of a quest's goal (ADR-107 D3), asked by the server and the client.</summary>
public static class QuestGoalRules
{
    /// <summary>The <c>quests.json</c> target of a <see cref="QuestGoalKind.Sleep"/> goal that only an inn bed meets.</summary>
    public const string InnTarget = "inn";

    /// <summary>The deed target of a sleep in a bed of an inn, and the wanted target of the goal that asks for one.</summary>
    public const uint InnBed = 1U;

    /// <summary>Where a goal of <paramref name="kind"/> gets its progress.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No rule covers the kind.</exception>
    public static QuestGoalSource SourceOf(QuestGoalKind kind) => kind switch
    {
        QuestGoalKind.Gather => QuestGoalSource.Items,
        QuestGoalKind.Talk => QuestGoalSource.HandIn,
        QuestGoalKind.Kill or QuestGoalKind.Boss or QuestGoalKind.Craft or QuestGoalKind.Build or QuestGoalKind.Reach or
        QuestGoalKind.Sleep or QuestGoalKind.Fish or QuestGoalKind.Enhance or QuestGoalKind.TowerFloor or
        QuestGoalKind.RiftTier or QuestGoalKind.WorldBoss or QuestGoalKind.Socket or QuestGoalKind.Harvest or
        QuestGoalKind.Tame or QuestGoalKind.Outpost or QuestGoalKind.Treasure or QuestGoalKind.Bounty or
        QuestGoalKind.SeaChest => QuestGoalSource.Deeds,
        QuestGoalKind.None or _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No rule covers this goal."),
    };

    /// <summary>Whether a deed counts for a goal of <paramref name="kind"/>.</summary>
    /// <param name="kind">The goal.</param>
    /// <param name="deed">What was done.</param>
    /// <param name="target">What it was done to.</param>
    /// <param name="wanted">The target of the goal; 0 when it has none (for a boss: any boss; for a sleep: any bed).</param>
    /// <param name="targetIsBoss">Whether <paramref name="target"/> is a boss.</param>
    public static bool Counts(QuestGoalKind kind, PlayerDeed deed, uint target, uint wanted, bool targetIsBoss) => kind switch
    {
        QuestGoalKind.Kill => deed == PlayerDeed.Kill && target == wanted,
        QuestGoalKind.Boss => deed == PlayerDeed.Kill && (wanted == 0U ? targetIsBoss : target == wanted),
        QuestGoalKind.Craft => deed == PlayerDeed.Craft && target == wanted,
        QuestGoalKind.Build => deed == PlayerDeed.Build && target == wanted,
        QuestGoalKind.Reach => deed == PlayerDeed.Reach && target == wanted,
        QuestGoalKind.Sleep => deed == PlayerDeed.Sleep && (wanted == 0U || target == wanted),
        QuestGoalKind.Fish => deed == PlayerDeed.Fish,
        QuestGoalKind.Enhance => deed == PlayerDeed.Enhance,
        QuestGoalKind.TowerFloor => deed == PlayerDeed.TowerFloor,
        QuestGoalKind.RiftTier => deed == PlayerDeed.RiftTier,
        QuestGoalKind.WorldBoss => deed == PlayerDeed.WorldBoss,
        QuestGoalKind.Socket => deed == PlayerDeed.Socket,
        QuestGoalKind.Harvest => deed == PlayerDeed.Harvest,
        QuestGoalKind.Tame => deed == PlayerDeed.Tame,
        QuestGoalKind.Outpost => deed == PlayerDeed.Outpost,
        QuestGoalKind.Treasure => deed == PlayerDeed.Treasure,
        QuestGoalKind.Bounty => deed == PlayerDeed.Bounty,
        QuestGoalKind.SeaChest => deed == PlayerDeed.SeaChest,
        QuestGoalKind.None or QuestGoalKind.Gather or QuestGoalKind.Talk or _ => false,
    };

    /// <summary>Whether the goal is a height reached (a floor, a tier) rather than one more of something.</summary>
    public static bool IsHeight(QuestGoalKind kind) => kind is QuestGoalKind.TowerFloor or QuestGoalKind.RiftTier;

    /// <summary>Whether a stored best counts at once when the quest is taken and on entry (ADR-121 D2).</summary>
    public static bool HasStoredBest(QuestGoalKind kind) => IsHeight(kind);

    /// <summary>Where the goal stands after a deed that counts.</summary>
    public static long ProgressAfter(QuestGoalKind kind, long progress, int amount) => IsHeight(kind) ? amount : progress + amount;

    /// <summary>How many of <paramref name="itemId"/> the slots hold.</summary>
    public static long Held(ReadOnlySpan<ItemSlot> slots, uint itemId)
    {
        long held = 0L;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].ItemId == itemId)
            {
                held += slots[i].Quantity;
            }
        }

        return held;
    }

    /// <summary>How much the goal needs; a talk quest is done once, when it is handed in.</summary>
    public static int Needed(QuestDefinition quest)
    {
        ArgumentNullException.ThrowIfNull(quest);
        return quest.Kind == QuestGoalKind.Talk ? 1 : quest.Count;
    }

    /// <summary>Whether counted progress reaches what the goal needs.</summary>
    public static bool IsReached(QuestDefinition quest, long progress) => progress >= Needed(quest);

    /// <summary>Whether the goal is met: a talk quest beside its NPC, any other by its progress.</summary>
    public static bool IsMet(QuestDefinition quest, long progress, bool besideNpc)
    {
        ArgumentNullException.ThrowIfNull(quest);
        return quest.Kind == QuestGoalKind.Talk ? besideNpc : IsReached(quest, progress);
    }
}
