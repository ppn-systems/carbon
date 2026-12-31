// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Quests.S2C;
using Carbon.Desktop.Networking.Player.Activities;
using Carbon.Progression.Quests;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>quest:&lt;kind&gt;</c>: the quest book at the first quest of a goal kind, accepted with half its count.
/// <c>quest-done:&lt;kind&gt;</c>: the same, ready, and handed in after a moment, so that the frames after the capture show
/// the finished letter. The status is pushed again each frame: the server's own would otherwise take its place.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
/// <param name="handsIn">Whether the quest is handed in.</param>
internal sealed class QuestPreview(PreviewSeed seed, bool handsIn) : UiPreview
{
    // The frame the capture is taken on is the twentieth, so the moment starts just after it.
    private const int HandInFrame = 21;

    private int _frame;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (seed.Session.Quests is not QuestSession quests ||
            !Enum.TryParse(seed.Argument, ignoreCase: true, out QuestGoalKind kind) ||
            !TryFind(quests.Catalog, kind, out int index))
        {
            return null;
        }

        if (!seed.Hud.QuestWindow.IsOpen)
        {
            seed.Hud.QuestWindow.Open(0UL);
        }

        QuestDefinition quest = quests.Catalog[index];
        bool finished = handsIn && ++_frame >= HandInFrame;
        using QuestChangedEvent status = new()
        {
            Completed = (ushort)(finished ? index + 1 : index),
            Accepted = !finished,
            Progress = (uint)(handsIn ? quest.Count : quest.Count / 2),
            Tracked = true,
        };
        if (finished && _frame == HandInFrame)
        {
            seed.Hud.QuestWindow.HandIn.Asked(index);
        }

        quests.OnStatus(status);
        return null;
    }

    private static bool TryFind(QuestCatalog catalog, QuestGoalKind kind, out int index)
    {
        for (index = 0; index < catalog.Count; index++)
        {
            if (catalog[index].Kind == kind)
            {
                return true;
            }
        }

        return false;
    }
}
