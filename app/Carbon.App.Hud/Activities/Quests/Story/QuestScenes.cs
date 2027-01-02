// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;

namespace Carbon.App.Hud.Activities.Quests.Story;

/// <summary>
/// The scenes of the story (ADR-223 D9): the pages <c>scene.&lt;id&gt;.&lt;n&gt;.text</c> with their
/// <c>scene.&lt;id&gt;.&lt;n&gt;.speaker</c>, from 1 until a number has no words. The ending is one letter (ADR-223 D6):
/// its pages are read as the paragraphs of one page.
/// </summary>
internal static class QuestScenes
{
    /// <summary>The scene that opens the story, shown to a character who has finished nothing.</summary>
    public const string Opening = "awakening";

    /// <summary>The scene the book opens with when the chain is over.</summary>
    public const string Ending = "ending";

    /// <summary>The pages of scene <paramref name="id"/> for the character's answers; none when it has no words.</summary>
    public static IReadOnlyList<QuestScenePage> Read(string id, in QuestAnswers answers)
    {
        ArgumentNullException.ThrowIfNull(id);
        List<QuestScenePage> pages = [];
        for (int number = 1; id.Length > 0; number++)
        {
            string prefix = "scene." + id + "." + NumberText.Ungrouped(number);
            if (QuestText.Pick(prefix + ".text", in answers) is not { } text)
            {
                break;
            }

            pages.Add(new QuestScenePage(text, QuestText.Pick(prefix + ".speaker", in answers) is { } who ? ArchetypeOf(GameText.Get(who)) : 0));
        }

        return id == Ending && pages.Count > 1 ? [AsOneLetter(pages)] : pages;
    }

    // The first page, with the words of the others as its further paragraphs.
    private static QuestScenePage AsOneLetter(List<QuestScenePage> pages)
    {
        string[] more = new string[pages.Count - 1];
        for (int i = 0; i < more.Length; i++)
        {
            more[i] = pages[i + 1].TextKey;
        }

        return pages[0] with { More = string.Join(' ', more) };
    }

    /// <summary>The archetype of the NPC code <paramref name="code"/>, or 0 when no NPC has it.</summary>
    public static int ArchetypeOf(string code) => NpcCatalog.Embedded.TryGetByCode(code, out NpcArchetypeSpec npc) ? npc.ArchetypeId : 0;
}
