// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Progression.Quests;

namespace Carbon.App.Hud.Activities.Quests.Presentation;

/// <summary>What the stage of a quest's letter shows: the thing the goal asks for, or one that stands for it.</summary>
/// <param name="Kind">What sort of thing it is.</param>
/// <param name="Code">Its id in the catalog of that sort.</param>
internal readonly record struct QuestPicture(QuestPictureKind Kind, string Code)
{
    /// <summary>The one mapping from a goal to its picture; every goal has one.</summary>
    public static QuestPicture Of(QuestDefinition quest)
    {
        ArgumentNullException.ThrowIfNull(quest);
        return quest.Kind switch
        {
            QuestGoalKind.Gather or QuestGoalKind.Craft => Item(quest.Target),
            QuestGoalKind.Kill => Monster(quest.Target),
            QuestGoalKind.Boss => Monster(quest.Target.Length > 0 ? quest.Target : "slime_king"),
            QuestGoalKind.Talk => Npc(quest.Target),
            QuestGoalKind.Build => Structure(quest.Target),
            QuestGoalKind.Reach => quest.Target == "Cavern" ? Structure(nameof(StructureKind.CaveEntrance)) : new QuestPicture(QuestPictureKind.Prop, nameof(MapPropKind.OakTree)),
            QuestGoalKind.Sleep => Structure(quest.Target == QuestGoalRules.InnTarget ? nameof(StructureKind.InnSign) : nameof(StructureKind.WoodBed)),
            QuestGoalKind.Fish => Item("wood_rod"),
            QuestGoalKind.Enhance => Structure(nameof(StructureKind.ForgeAnvil)),
            QuestGoalKind.TowerFloor => Npc("tower_keeper"),
            QuestGoalKind.RiftTier => Npc("rift_keeper"),
            QuestGoalKind.WorldBoss => Monster("gnoll_warchief"),
            QuestGoalKind.Socket => Item("rough_gem"),
            QuestGoalKind.Harvest => Item("wheat"),
            QuestGoalKind.Tame => Item("taming_bait"),
            QuestGoalKind.Outpost => Structure(nameof(StructureKind.WarBanner)),
            QuestGoalKind.Treasure => Item("old_treasure_map"),
            QuestGoalKind.Bounty => Structure(nameof(StructureKind.BountyBoard)),
            QuestGoalKind.SeaChest => Structure(nameof(StructureKind.SeaChest)),
            QuestGoalKind.None or _ => throw new ArgumentOutOfRangeException(nameof(quest), quest.Kind, "No picture covers this goal."),
        };
    }

    private static QuestPicture Item(string code) => new(QuestPictureKind.Item, code);

    private static QuestPicture Monster(string code) => new(QuestPictureKind.Monster, code);

    private static QuestPicture Npc(string code) => new(QuestPictureKind.Npc, code);

    private static QuestPicture Structure(string kind) => new(QuestPictureKind.Structure, kind);
}
