// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>What a <see cref="C2S.QuestCommand"/> asks for (ADR-107 D7).</summary>
public enum QuestAction : byte
{
    /// <summary>Accept the current quest of the chain.</summary>
    Accept = 1,

    /// <summary>Turn the accepted quest in and take its reward.</summary>
    TurnIn = 2,

    /// <summary>Show or hide the tracker line.</summary>
    Track = 3,
}
