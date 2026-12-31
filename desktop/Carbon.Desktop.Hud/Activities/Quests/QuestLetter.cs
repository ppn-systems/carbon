// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Activities.Quests;

/// <summary>
/// The page of a letter between its stage and its foot: who speaks, the title and the words, and the goal with its gauge.
/// The speaker stands beside the words unless they are what the stage shows.
/// </summary>
internal sealed class QuestLetter
{
    private readonly IQuestSession _quests;
    private readonly IWorldInventoryView _inventory;

    internal QuestLetter(IQuestSession quests, IWorldInventoryView inventory)
    {
        _quests = quests;
        _inventory = inventory;
    }

    private readonly CachedLabel<(string Id, bool Horn, int Version)> _text = new();
    private readonly CachedLabel<(string Id, long Progress, int Count, int Version)> _count = new();
    private readonly CachedLabel<string> _titleKey = new();
    private readonly CachedLabel<(string Id, bool Horn)> _goalKey = new();
    private readonly SpeakerHead _head = new();

    /// <summary>The words of a quest; the first quest's name the key that boards the balloon, the first night's the key that lies down.</summary>
    public static string BodyText(string questId, bool namesHorn = false) => GameText.Format(
        QuestWords.TextKey(questId, namesHorn),
        new TextArg("key", GameText.KeyName(GameAction.Interact)),
        new TextArg("rest", GameText.KeyName(GameAction.Rest)));

    /// <summary>The archetype that stands beside the words, or 0: nobody speaks, or the speaker is on the stage.</summary>
    public static int Portrayed(int speaker, QuestSubject subject) =>
        subject.Kind == QuestPictureKind.Npc && subject.Id == (uint)speaker ? 0 : speaker;

    public void DrawSkin(in HudWindowFrame f, in QuestPage page, in RectangleF panel)
    {
        long progress = page.Progress(_quests);
        RectangleF gauge = QuestWindowLayout.Gauge(in panel);
        UiGauge.Draw(
            f.SpriteBatch, f.Skin, in gauge, (float)progress / QuestGoalRules.Needed(page.Quest),
            QuestGoalRules.IsReached(page.Quest, progress) ? UiPalette.SuccessText : UiPalette.Ember);
        if (page.Speaker != 0)
        {
            RectangleF portrait = QuestWindowLayout.Portrait(in panel);
            f.Skin.DrawFill(f.SpriteBatch, in portrait, UiPalette.GlassCell);
        }
    }

    public void DrawGeometry(in HudWindowFrame f, in QuestPage page, in RectangleF panel)
    {
        if (page.Speaker == 0 || f.Art is not { } art || !art.TryGetNpc((ushort)page.Speaker, out CompiledVectorRig? rig))
        {
            return;
        }

        RectangleF portrait = QuestWindowLayout.Portrait(in panel);
        InterfaceArt.Portrait(f.Geometry, _head.Of(rig), portrait.Center + new Vector2(0f, 2f), QuestWindowLayout.PortraitSide, art, f.AnimTime);
    }

    public void DrawText(in HudWindowFrame f, in QuestPage page, in RectangleF panel)
    {
        BitmapFont font = f.Font;
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        QuestDefinition quest = page.Quest;
        RectangleF words = QuestWindowLayout.Words(in panel, page.Speaker != 0);
        string title = GameText.Get(_titleKey.Get(quest.Id, static id => "quest." + id + ".title"));
        UiText.DrawTruncatedOutlinedString(f.SpriteBatch, font, title, new Vector2(words.X, words.Y), words.Width, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
        bool horn = QuestWords.NamesHorn(quest, _inventory.Items.Rules);
        string text = _text.Get((quest.Id, horn, version), static k => BodyText(k.Id, k.Horn));
        float top = words.Y + MathF.Round(font.LineHeight * UiMetrics.TitleScale) + UiMetrics.Space1;
        f.SpriteBatch.DrawOutlinedString(
            font, text, new Vector2(words.X, top), new TextLayoutOptions(maxWidth: words.Width, wordWrap: true), UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        this.DrawGoal(in f, in page, in panel);
    }

    private void DrawGoal(in HudWindowFrame f, in QuestPage page, in RectangleF panel)
    {
        QuestDefinition quest = page.Quest;
        long progress = page.Progress(_quests);
        string count = _count.Get(
            (quest.Id, progress, QuestGoalRules.Needed(quest), GameText.Current.Version),
            static k => GameText.Format("quest.progress", new TextArg("progress", k.Progress), new TextArg("count", k.Count)));
        RectangleF goal = QuestWindowLayout.Goal(in panel);
        float width = f.Font.MeasureString(count, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        ColorRgba color = QuestGoalRules.IsReached(quest, progress) ? UiPalette.SuccessText : UiPalette.TextPrimary;
        f.SpriteBatch.DrawOutlinedString(f.Font, count, new Vector2(goal.Right - width, goal.Y), color, UiPalette.TextOutline, UiMetrics.BodyScale);
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, GameText.Get(_goalKey.Get(
                (quest.Id, QuestWords.NamesHorn(quest, _inventory.Items.Rules)), static k => QuestWords.GoalKey(k.Id, k.Horn))), new Vector2(goal.X, goal.Y), goal.Width - width - UiMetrics.Space2,
            color, UiPalette.TextOutline, UiMetrics.BodyScale);
    }
}
