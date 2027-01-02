// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Quests;

namespace Carbon.App.Abstractions.World.Activities.Runs;

/// <summary>The player's quest chain as the server last told it (ADR-107).</summary>
/// <param name="Received">Whether the server has sent it.</param>
/// <param name="Completed">Quests turned in; the current quest is the next one.</param>
/// <param name="Accepted">Whether the current quest is accepted.</param>
/// <param name="Progress">Progress of the accepted quest's goal.</param>
/// <param name="Tracked">Whether the tracker line is shown.</param>
/// <param name="Answers">What the character has answered to the choices of the story (ADR-223).</param>
public readonly record struct QuestView(bool Received, int Completed, bool Accepted, long Progress, bool Tracked, QuestAnswers Answers = default);
