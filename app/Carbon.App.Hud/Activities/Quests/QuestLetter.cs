// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Activities.Runs;
using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Activities.Quests.Story;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Quests;

namespace Carbon.App.Hud.Activities.Quests;

/// <summary>
/// The page of a letter between its stage and its foot: who speaks, the title, the level it is meant for and the words, and
/// the goal with its gauge. The words have parts (ADR-223 D8), and the keys and places stand apart from them.
/// </summary>
internal sealed class QuestLetter
{
    private readonly IQuestSession _quests;
    private readonly IWorldInventoryView _inventory;
    private readonly QuestProse _prose;
    private readonly QuestSpeaker _speaker;

    internal QuestLetter(IQuestSession quests, IWorldInventoryView inventory, QuestProse prose, QuestSpeaker speaker)
    {
        _quests = quests;
        _inventory = inventory;
        _prose = prose;
        _speaker = speaker;
    }

    private readonly CachedLabel<(string Id, long Progress, int Count, int Version)> _count = new();
    private readonly CachedLabel<string> _titleKey = new();
    private readonly CachedLabel<(string Id, bool Horn)> _goalKey = new();
    private readonly CachedLabel<(int Level, int Hero, int Version)> _level = new();
    private (string Id, QuestLetterPart Part, bool Current, bool Horn, QuestAnswers Answers, int Version) _picked;
    private (string? Words, string? Hint, string? Answer) _keys;

    /// <summary>The words of <paramref name="key"/> with the keys they name.</summary>
    public static string Words(string key) => GameText.Format(
        key,
        new TextArg("key", GameText.KeyName(GameAction.Interact)),
        new TextArg("rest", GameText.KeyName(GameAction.Rest)));

    /// <summary>
    /// Which part of the letter of <paramref name="quest"/> is read, and the keys of its words, its hint and the answer given
    /// to its choice. A missing <c>waiting</c> or <c>done</c> shows <c>text</c>; a finished letter has no hint.
    /// </summary>
    public static (string? Words, string? Hint, string? Answer) Keys(
        QuestDefinition quest, QuestLetterPart part, bool current, bool namesHorn, in QuestAnswers answers)
    {
        ArgumentNullException.ThrowIfNull(quest);
        string prefix = "quest." + quest.Id + ".";
        string horn = namesHorn ? "_horn" : string.Empty;
        string? words = part switch
        {
            QuestLetterPart.Waiting => Pick(prefix + "waiting", horn, in answers),
            QuestLetterPart.Done => Pick(prefix + "done", horn, in answers),
            QuestLetterPart.Text or _ => null,
        };
        words ??= Pick(prefix + "text", horn, in answers);
        string? hint = current && part != QuestLetterPart.Done ? Pick(prefix + "hint", horn, in answers) : null;
        byte given = current ? QuestAnswers.NotAnswered : answers.Of(quest.Choice);
        string? answer = given == QuestAnswers.NotAnswered
            ? null
            : QuestText.Pick("quest.choice." + QuestText.ChoiceId(quest.Choice) + (given == 1 ? ".1" : ".2"), in answers);
        return (words, hint, answer);
    }

    public void DrawSkin(in WindowFrame f, in QuestPage page, in RectangleF panel)
    {
        long progress = page.Progress(_quests);
        RectangleF gauge = QuestWindowLayout.Gauge(in panel);
        UiGauge.Draw(
            f.SpriteBatch, f.Skin, in gauge, (float)progress / QuestGoalRules.Needed(page.Quest),
            QuestGoalRules.IsReached(page.Quest, progress) ? UiPalette.SuccessText : UiPalette.Ember);
        if (page.Speaker != 0)
        {
            RectangleF portrait = QuestWindowLayout.Portrait(in panel);
            QuestSpeaker.DrawSkin(in f, in portrait);
        }

        RectangleF body = QuestWindowLayout.Body(in panel, page.Speaker != 0);
        this.Lay(f.Font, in page, in body);
        _prose.DrawSkin(f.SpriteBatch, f.Skin, in body, f.Mouse, page.PointerDown);
    }

    public void DrawGeometry(in WindowFrame f, in QuestPage page, in RectangleF panel)
    {
        RectangleF portrait = QuestWindowLayout.Portrait(in panel);
        _speaker.DrawGeometry(in f, page.Speaker, in portrait);
    }

    public void DrawText(in WindowFrame f, in QuestPage page, in RectangleF panel)
    {
        BitmapFont font = f.Font;
        ColorRgba outline = UiPalette.TextOutline;
        QuestDefinition quest = page.Quest;
        RectangleF words = QuestWindowLayout.Words(in panel, page.Speaker != 0);
        string title = GameText.Get(_titleKey.Get(quest.Id, static id => "quest." + id + ".title"));
        UiText.DrawTruncatedOutlinedString(f.SpriteBatch, font, title, new Vector2(words.X, words.Y), words.Width, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
        this.DrawByline(in f, in page, in words);
        RectangleF body = QuestWindowLayout.Body(in panel, page.Speaker != 0);
        _prose.DrawText(f.SpriteBatch, in body);
        this.DrawGoal(in f, in page, in panel);
    }

    private static string? Pick(string key, string horn, in QuestAnswers answers) =>
        (horn.Length > 0 ? QuestText.Pick(key + horn, in answers) : null) ?? QuestText.Pick(key, in answers);

    // Laid out again only when the words, the language or the face change.
    private void Lay(BitmapFont font, in QuestPage page, in RectangleF body)
    {
        QuestView view = _quests.View;
        QuestLetterPart part = !page.Current ? QuestLetterPart.Done
            : !view.Accepted ? QuestLetterPart.Text
            : page.Ready ? QuestLetterPart.Done
            : QuestLetterPart.Waiting;
        bool horn = QuestWords.NamesHorn(page.Quest, _inventory.Items.Rules);
        int version = GameText.Current.Version;
        (string, QuestLetterPart, bool, bool, QuestAnswers, int) picked = (page.Quest.Id, part, page.Current, horn, view.Answers, version);
        if (_picked != picked)
        {
            _picked = picked;
            _keys = Keys(page.Quest, part, page.Current, horn, view.Answers);
        }

        QuestProseKey key = new(_keys.Words, _keys.Hint, _keys.Answer, version, QuestProse.TextWidth(in body), font);
        if (_prose.Begin(in key))
        {
            if (_keys.Words is { } words)
            {
                _prose.Add(Words(words), UiPalette.TextPrimary);
            }

            if (_keys.Hint is { } hint)
            {
                _prose.Add(Words(hint), UiPalette.TextMuted);
            }

            if (_keys.Answer is { } answer)
            {
                _prose.Add(GameText.Format("quest.answered", new TextArg("answer", GameText.Get(answer))), UiPalette.EmberLight);
            }
        }

        _prose.Fit(in body);
    }

    // Who tells it on the left, the level it is meant for on the right.
    private void DrawByline(in WindowFrame f, in QuestPage page, in RectangleF words)
    {
        float y = words.Y + QuestWindowLayout.TitleH;
        int level = page.Quest.RecommendedLevel;
        bool below = page.HeroLevel > 0 && page.HeroLevel < level;
        string text = _level.Get(
            (level, below ? page.HeroLevel : 0, GameText.Current.Version),
            static k => k.Hero > 0
                ? GameText.Format("quest.level_low", new TextArg("level", k.Level), new TextArg("hero", k.Hero))
                : GameText.Format("quest.level", new TextArg("level", k.Level)));
        float width = f.Font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        f.SpriteBatch.DrawOutlinedString(
            f.Font, text, new Vector2(words.Right - width, y), below ? UiPalette.DangerText : UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        if (page.Speaker != 0)
        {
            UiText.DrawTruncatedOutlinedString(
                f.SpriteBatch, f.Font, _speaker.Name(page.Speaker), new Vector2(words.X, y), words.Width - width - UiMetrics.Space2,
                UiPalette.EmberLight, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }

    private void DrawGoal(in WindowFrame f, in QuestPage page, in RectangleF panel)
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
