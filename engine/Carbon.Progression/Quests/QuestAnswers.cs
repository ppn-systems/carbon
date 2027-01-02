// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Progression.Quests;

/// <summary>
/// What one character has answered to the choices of the story (ADR-223 D7): <see cref="NotAnswered"/>, or one of the two
/// options of a choice.
/// </summary>
/// <param name="FirstEmber">The answer to <see cref="QuestChoice.FirstEmber"/>.</param>
/// <param name="Confession">The answer to <see cref="QuestChoice.Confession"/>.</param>
/// <param name="Embers">The answer to <see cref="QuestChoice.Embers"/>.</param>
/// <param name="RootFire">The answer to <see cref="QuestChoice.RootFire"/>.</param>
public readonly record struct QuestAnswers(byte FirstEmber, byte Confession, byte Embers, byte RootFire)
{
    /// <summary>The value of a choice nobody has made.</summary>
    public const byte NotAnswered = 0;

    /// <summary>The number of options of every choice; they are 1 and 2.</summary>
    public const byte Options = 2;

    /// <summary>The answer to <paramref name="choice"/>; <see cref="NotAnswered"/> for none.</summary>
    public byte Of(QuestChoice choice) => choice switch
    {
        QuestChoice.FirstEmber => this.FirstEmber,
        QuestChoice.Confession => this.Confession,
        QuestChoice.Embers => this.Embers,
        QuestChoice.RootFire => this.RootFire,
        QuestChoice.None or _ => NotAnswered,
    };

    /// <summary>The answers with <paramref name="choice"/> answered. An answer once given is never changed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such choice or option.</exception>
    public QuestAnswers With(QuestChoice choice, byte answer)
    {
        ArgumentOutOfRangeException.ThrowIfZero(answer);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(answer, Options);
        if (this.Of(choice) != NotAnswered)
        {
            return this;
        }

        return choice switch
        {
            QuestChoice.FirstEmber => this with { FirstEmber = answer },
            QuestChoice.Confession => this with { Confession = answer },
            QuestChoice.Embers => this with { Embers = answer },
            QuestChoice.RootFire => this with { RootFire = answer },
            QuestChoice.None or _ => throw new ArgumentOutOfRangeException(nameof(choice), choice, "No such choice."),
        };
    }
}
