// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Progression.Quests;

/// <summary>
/// A character's place in the quest chain (ADR-107 D8) and what can happen to it. It is saved in the character's own row,
/// so a reward and the quest that paid it are committed together.
/// </summary>
/// <param name="Completed">Quests turned in; the current quest is the next one.</param>
/// <param name="QuestId">Id of the current quest, which finds its place again (ADR-121 D5); none when the chain is over.</param>
/// <param name="Accepted">Whether the current quest is accepted.</param>
/// <param name="Progress">Progress of the accepted quest's goal.</param>
/// <param name="Hidden">Whether the player hid the tracker line.</param>
public readonly record struct CharacterQuest(int Completed, bool Accepted, long Progress, bool Hidden, string? QuestId = null)
{
    /// <summary>
    /// What the character has answered in the story. It belongs to the character, not to the current quest, and stays when
    /// the chain moves on.
    /// </summary>
    public QuestAnswers Answers { get; init; }

    /// <summary>The quest at a place of the chain, not yet accepted; past the end there is no id.</summary>
    public static CharacterQuest Offered(QuestCatalog chain, int index, bool hidden)
    {
        ArgumentNullException.ThrowIfNull(chain);
        return new CharacterQuest(index, Accepted: false, Progress: 0L, hidden, index < chain.Count ? chain[index].Id : null);
    }

    /// <summary>
    /// The place found again in <paramref name="chain"/> (ADR-121 D5): the saved id says where the character is. A quest
    /// that is gone is offered anew at the saved count.
    /// </summary>
    public CharacterQuest FoundIn(QuestCatalog chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        int index = chain.IndexOf(this.QuestId);
        return index >= 0
            ? this with { Completed = index }
            : Offered(chain, Math.Min(this.Completed, chain.Count), this.Hidden) with { Answers = this.Answers };
    }

    /// <summary>The current quest taken, with nothing done yet. The chain must not be over.</summary>
    public CharacterQuest Accept(QuestCatalog chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        return this with { Accepted = true, Progress = 0L, QuestId = chain[this.Completed].Id };
    }

    /// <summary>
    /// The goal at <paramref name="progress"/> of <paramref name="count"/>: progress only rises and stops at the count.
    /// </summary>
    /// <param name="progress">What the goal stands at now.</param>
    /// <param name="count">What the goal needs.</param>
    /// <param name="ready">Whether this step met the goal.</param>
    /// <returns>This place unchanged when nothing rose.</returns>
    public CharacterQuest Advance(long progress, int count, out bool ready)
    {
        long next = Math.Min(progress, count);
        ready = next > this.Progress && next == count;
        return next > this.Progress ? this with { Progress = next } : this;
    }

    /// <summary>The choice of the current quest answered, for a hand-in that <see cref="QuestChoiceRules"/> allows.</summary>
    public CharacterQuest Answer(QuestChoice choice, byte answer) =>
        answer == QuestAnswers.NotAnswered ? this : this with { Answers = this.Answers.With(choice, answer) };

    /// <summary>The tracker line shown or hidden.</summary>
    public CharacterQuest Track(bool tracked) => this with { Hidden = !tracked };

    /// <summary>The next quest of the chain, offered; the answers stay.</summary>
    public CharacterQuest PassOn(QuestCatalog chain) => Offered(chain, this.Completed + 1, this.Hidden) with { Answers = this.Answers };
}
