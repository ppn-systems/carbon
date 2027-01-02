// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Quests;

/// <summary>Whether a request about the current quest fits the place the character stands at.</summary>
public enum QuestVerdict : byte
{
    /// <summary>The request fits.</summary>
    Allowed,

    /// <summary>There is no quest left.</summary>
    ChainOver,

    /// <summary>The current quest is not accepted, or there is none.</summary>
    NotAccepted,

    /// <summary>The current quest is accepted already.</summary>
    AlreadyAccepted,

    /// <summary>The current quest may not be passed over.</summary>
    NotSkippable,

    /// <summary>A talk quest away from its NPC.</summary>
    NotBesideNpc,

    /// <summary>The goal is not met yet.</summary>
    GoalNotMet,

    /// <summary>The answer of a hand-in is missing, unknown or not called for.</summary>
    AnswerRefused,
}
