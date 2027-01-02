// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Progression.Quests;

namespace Carbon.App.Hud.Activities.Quests.Story;

/// <summary>
/// Where the book is in a scene or a question. It sends nothing: the window does, once the last step is done. A story ends
/// early when the hero moves or is hit, and leaving it keeps nothing.
/// </summary>
internal sealed class QuestStory
{
    // How far the hero may drift, in world units, before it counts as moving; the server corrects positions a little.
    private const float MovedUnits = 6f;

    private IReadOnlyList<QuestScenePage> _pages = [];
    private Vector2 _stoodAt;
    private float _health;

    public QuestStoryStep Step { get; private set; }

    public QuestStoryOccasion Occasion { get; private set; }

    /// <summary>Gets the character's answers when the story began, which pick its words.</summary>
    public QuestAnswers Answers { get; private set; }

    /// <summary>Gets the quest that is handed in or read, or <see langword="null"/> for the opening and the ending.</summary>
    public QuestDefinition? Quest { get; private set; }

    /// <summary>Gets the place of <see cref="Quest"/> in the chain, by which a passed hand-in is noticed.</summary>
    public int Index { get; private set; }

    public int PageNumber { get; private set; }

    public int PageCount => _pages.Count;

    public QuestScenePage Page => _pages[this.PageNumber];

    public bool IsLastPage => this.PageNumber == _pages.Count - 1;

    /// <summary>Gets the option that waits to be confirmed, 1 or 2, else 0.</summary>
    public byte Picked { get; private set; }

    public bool Running => this.Step != QuestStoryStep.None;

    /// <summary>Starts the pages of a scene; returns whether there is one to show.</summary>
    public bool Tell(
        IReadOnlyList<QuestScenePage> pages, QuestStoryOccasion occasion, QuestDefinition? quest, int index, in QuestAnswers answers, Vector2 stands,
        float health)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (pages.Count == 0)
        {
            return false;
        }

        this.Start(QuestStoryStep.Scene, occasion, quest, index, in answers, stands, health);
        _pages = pages;
        return true;
    }

    /// <summary>Puts the question of the quest's choice.</summary>
    public void Ask(QuestDefinition quest, int index, in QuestAnswers answers, Vector2 stands, float health) =>
        this.Start(QuestStoryStep.Question, QuestStoryOccasion.HandIn, quest, index, in answers, stands, health);

    /// <summary>Turns to the next page; returns whether there was one.</summary>
    public bool Turn()
    {
        if (this.Step != QuestStoryStep.Scene || this.IsLastPage)
        {
            return false;
        }

        this.PageNumber++;
        return true;
    }

    public void Pick(byte option) => this.Picked = option;

    /// <summary>Gets whether the hero still stands and is unhurt since the story began; otherwise ends it.</summary>
    public void Watch(Vector2 stands, float health)
    {
        if (!this.Running)
        {
            return;
        }

        if (health < _health || Vector2.DistanceSquared(stands, _stoodAt) > MovedUnits * MovedUnits)
        {
            this.End();
            return;
        }

        // Healing raises what a later hit is measured against.
        _health = health;
    }

    public void End()
    {
        this.Step = QuestStoryStep.None;
        this.Quest = null;
        this.Picked = 0;
        this.PageNumber = 0;
        _pages = [];
    }

    private void Start(
        QuestStoryStep step, QuestStoryOccasion occasion, QuestDefinition? quest, int index, in QuestAnswers answers, Vector2 stands, float health)
    {
        this.End();
        this.Step = step;
        this.Occasion = occasion;
        this.Quest = quest;
        this.Index = index;
        this.Answers = answers;
        _stoodAt = stands;
        _health = health;
    }
}
