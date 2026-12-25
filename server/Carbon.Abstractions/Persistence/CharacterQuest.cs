// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// A character's place in the quest chain (ADR-107 D8). It is saved in the character's own row, so a reward and the
/// quest that paid it are committed together.
/// </summary>
/// <param name="Completed">Quests turned in; the current quest is the next one.</param>
/// <param name="QuestId">Id of the current quest, which finds its place again (ADR-121 D5); none when the chain is over.</param>
/// <param name="Accepted">Whether the current quest is accepted.</param>
/// <param name="Progress">Progress of the accepted quest's goal.</param>
/// <param name="Hidden">Whether the player hid the tracker line.</param>
public readonly record struct CharacterQuest(int Completed, bool Accepted, long Progress, bool Hidden, string? QuestId = null);
