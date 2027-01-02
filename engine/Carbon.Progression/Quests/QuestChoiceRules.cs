// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Progression.Quests;

/// <summary>Whether an answer goes with a hand-in (ADR-223 D14), asked by the server and the client.</summary>
public static class QuestChoiceRules
{
    /// <summary>Whether the hand-in of <paramref name="quest"/> needs an answer: it asks a choice not made yet.</summary>
    public static bool IsDue(QuestDefinition quest, in QuestAnswers answers)
    {
        ArgumentNullException.ThrowIfNull(quest);
        return quest.Choice != QuestChoice.None && answers.Of(quest.Choice) == QuestAnswers.NotAnswered;
    }

    /// <summary>Whether the choice of <paramref name="quest"/> is made already.</summary>
    public static bool IsGiven(QuestDefinition quest, in QuestAnswers answers)
    {
        ArgumentNullException.ThrowIfNull(quest);
        return answers.Of(quest.Choice) != QuestAnswers.NotAnswered;
    }

    /// <summary>
    /// Whether <paramref name="answer"/> may go with the hand-in: one of the options where an answer is due, nothing
    /// anywhere else.
    /// </summary>
    public static QuestVerdict MayAnswer(QuestDefinition quest, in QuestAnswers answers, byte answer) =>
        IsDue(quest, in answers)
            ? answer is >= 1 and <= QuestAnswers.Options ? QuestVerdict.Allowed : QuestVerdict.AnswerRefused
            : answer == QuestAnswers.NotAnswered ? QuestVerdict.Allowed : QuestVerdict.AnswerRefused;
}
