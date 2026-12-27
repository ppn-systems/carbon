// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Quests.C2S;

namespace Carbon.Contracts.Adventures.Quests;

/// <summary>What a <see cref="QuestCommand"/> asks for (ADR-107 D7).</summary>
public enum QuestAction : byte
{
    /// <summary>Accept the current quest of the chain.</summary>
    Accept = 1,

    /// <summary>Turn the accepted quest in and take its reward.</summary>
    TurnIn = 2,

    /// <summary>Show or hide the tracker line.</summary>
    Track = 3,

    /// <summary>Pass over a quest that needs other players, for no reward (ADR-121 D3).</summary>
    Skip = 4,
}
