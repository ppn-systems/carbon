// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Quests;

/// <summary>What a quest asks for (ADR-107 D3). The names are the <c>quests.json</c> <c>kind</c> values.</summary>
public enum QuestGoalKind : byte
{
    /// <summary>Invalid.</summary>
    None = 0,

    /// <summary>Kill monsters; the target is a <c>monsters.json</c> id.</summary>
    Kill = 1,

    /// <summary>Carry items; the target is an item code.</summary>
    Gather = 2,

    /// <summary>Craft items; the target is an item code.</summary>
    Craft = 3,

    /// <summary>Own a structure; the target is a structure kind name.</summary>
    Build = 4,

    /// <summary>Sleep in a bed; no target.</summary>
    Sleep = 5,

    /// <summary>Visit a biome; the target is a biome name.</summary>
    Reach = 6,

    /// <summary>Turn the quest in next to an NPC; the target is an NPC code.</summary>
    Talk = 7,

    /// <summary>Catch fish; no target.</summary>
    Fish = 8,

    /// <summary>Succeed at enhancing gear; no target.</summary>
    Enhance = 9,

    /// <summary>Reach a character level; the count is the level, no target.</summary>
    Realm = 10,

    /// <summary>Kill a boss; the target is a boss's monster id, or empty for any boss.</summary>
    Boss = 11,
}
