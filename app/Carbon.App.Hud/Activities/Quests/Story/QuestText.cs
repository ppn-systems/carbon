// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Localization;
using Carbon.Progression.Quests;

namespace Carbon.App.Hud.Activities.Quests.Story;

/// <summary>
/// The one place that picks the words of the story (ADR-223 D6). A key may have a form for an answer already given, by the
/// suffix <c>.&lt;choice&gt;_&lt;1|2&gt;</c>; with several that fit, the latest choice wins, and without one the plain key
/// is taken. Building a key allocates, so callers keep what they are given.
/// </summary>
internal static class QuestText
{
    /// <summary>Gets the name of <paramref name="choice"/> in keys, as <c>quests.json</c> writes it.</summary>
    public static string ChoiceId(QuestChoice choice) => choice switch
    {
        QuestChoice.FirstEmber => "first_ember",
        QuestChoice.Confession => "confession",
        QuestChoice.Embers => "embers",
        QuestChoice.RootFire => "root_fire",
        QuestChoice.None or _ => throw new ArgumentOutOfRangeException(nameof(choice), choice, "No such choice."),
    };

    /// <summary>The key to read for <paramref name="key"/>, or <see langword="null"/> when the locale has no words for it.</summary>
    public static string? Pick(string key, in QuestAnswers answers)
    {
        ILocalizer words = GameText.Current;
        for (QuestChoice choice = QuestChoice.RootFire; choice != QuestChoice.None; choice--)
        {
            byte answer = answers.Of(choice);
            if (answer != QuestAnswers.NotAnswered)
            {
                string form = key + "." + ChoiceId(choice) + (answer == 1 ? "_1" : "_2");
                if (words.TryGet(form, out _))
                {
                    return form;
                }
            }
        }

        return words.TryGet(key, out _) ? key : null;
    }
}
