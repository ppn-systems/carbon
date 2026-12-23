// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Quests;

/// <summary>One stack of a quest reward.</summary>
public sealed record QuestRewardItem
{
    /// <summary>Item code of <c>items.json</c>.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Quantity.</summary>
    public int Count { get; set; } = 1;
}
