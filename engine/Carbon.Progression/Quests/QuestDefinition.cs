// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Progression.Quests;

/// <summary>
/// One quest of the chain. Its player text is in the locale files under <c>quest.&lt;id&gt;.*</c>.
/// </summary>
public sealed record QuestDefinition
{
    /// <summary>Stable lower_snake id.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Chapter, 1 to 5.</summary>
    public int Chapter { get; set; }

    /// <summary>What is asked.</summary>
    public QuestGoalKind Kind { get; set; }

    /// <summary>What it is asked of; see <see cref="QuestGoalKind"/>.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>How many times, or the level for <see cref="QuestGoalKind.Realm"/>.</summary>
    public int Count { get; set; } = 1;

    /// <summary>
    /// Biome names where the goal can be met, written by hand, so the client can point there without the server's spawn
    /// tables (ADR-122 D3). <c>Cavern</c> stands for the nearest cave entrance.
    /// </summary>
    public IReadOnlyList<string> Guide { get; set; } = [];

    /// <summary>Gold paid on turn-in.</summary>
    public long Gold { get; set; }

    /// <summary>Experience paid on turn-in.</summary>
    public long Xp { get; set; }

    /// <summary>Items given on turn-in.</summary>
    public IReadOnlyList<QuestRewardItem> Items { get; set; } = [];
}
