// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Activities.Quests;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Windows.Stations;
using Carbon.App.Networking.Player.Activities;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Adventures.Quests.S2C;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Quests;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>quest-story:&lt;letter|scene|choice|confirm&gt;</c>: the quest book at a quest of the preview's own, which has a scene
/// and a choice: its letter, the first page of its scene, its question, and its question with an option picked. The book is
/// pressed as a player would press it. The shipped story has no such quest yet, so the scene's and the choice's words are
/// the tool's own (<c>PreviewWords</c>).
/// </summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class QuestStoryPreview(PreviewSeed seed) : UiPreview
{
    // The canvas of every 16:9 window.
    private const int CanvasWidth = 1280;
    private const int CanvasHeight = 720;

    private const string Chain =
        """
        {"version":1,"quests":[
          {"id":"first_hunt","chapter":1,"kind":"Kill","target":"wild_slime","count":5,"speaker":"elder","recommendedLevel":3,
           "gold":25,"xp":600,"scene":"preview","choice":"first_ember"}
        ]}
        """;

    private int _frame;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (seed.Session.Quests is not QuestSession quests)
        {
            return null;
        }

        _frame++;
        bool letter = seed.Argument == "letter";
        if (_frame == 1)
        {
            _ = GameText.ApplyModOverlays([Path.Combine(AppContext.BaseDirectory, "PreviewWords")]);
            ConfigCatalogEntry chain = new(QuestCatalog.DocumentName, 0UL, 1U, Encoding.UTF8.GetBytes(Chain));
            _ = CatalogOf(quests).Apply(new ConfigCatalog(1U, [chain]));
        }

        using QuestChangedEvent status = new()
        {
            Accepted = !letter,
            Progress = letter ? 0U : (uint)quests.Catalog[0].Count,
            Tracked = true,
        };
        quests.OnStatus(status);

        QuestWindow window = seed.Hud.QuestWindow;
        if (_frame == 1)
        {
            window.Open(0UL);
        }

        if (letter || _frame is < 4 or > 14)
        {
            return null;
        }

        RectangleF panel = QuestWindowLayout.Panel(CanvasWidth, CanvasHeight);
        bool question = seed.Argument is "choice" or "confirm";
        // Hand in, which shows the scene's first page; then pass over the scene to the question; then pick an option.
        if (_frame == 4)
        {
            Press(window, QuestWindowLayout.Primary(in panel));
        }
        else if (_frame == 8 && question)
        {
            Press(window, QuestWindowLayout.Skip(in panel));
        }
        else if (_frame == 12 && seed.Argument == "confirm")
        {
            Press(window, QuestWindowLayout.Option(in panel, 1));
        }

        return null;
    }

    private static void Press(QuestWindow window, in RectangleF button) =>
        _ = window.HandlePointer(new WindowInput(button.Center, CanvasWidth, CanvasHeight, LeftPressed: true));

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_catalog")]
    private static extern ref SyncedQuestCatalog CatalogOf(QuestSession session);
}
