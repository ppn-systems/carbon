// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Activities.Quests.Presentation;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Quests;

namespace Carbon.App.Hud.Activities.Quests.Story;

/// <summary>The card of the book while it tells: a page of a scene, or the question of a choice.</summary>
internal sealed class QuestStoryView
{
    private readonly QuestStory _story;
    private readonly QuestProse _prose;
    private readonly QuestSpeaker _speaker;
    private readonly CachedLabel<(int Page, int Pages, int Version)> _number = new();
    private readonly CachedLabel<(string Key, int Version)> _pass = new();
    private readonly OptionText[] _options = [new(), new()];
    private (QuestDefinition? Quest, QuestAnswers Answers, int Version) _asked;
    private string? _askKey;

    public QuestStoryView(QuestStory story, QuestProse prose, QuestSpeaker speaker)
    {
        _story = story;
        _prose = prose;
        _speaker = speaker;
    }

    /// <summary>The picture over a scene: the one who speaks, or nothing.</summary>
    public QuestSubject Subject => new(QuestPictureKind.Npc, _story.Step == QuestStoryStep.Scene ? (uint)_story.Page.Speaker : 0U);

    public void DrawSkin(in WindowFrame f, in RectangleF panel, bool pointerDown)
    {
        if (_story.Step == QuestStoryStep.Scene)
        {
            this.DrawSceneSkin(in f, in panel, pointerDown);
        }
        else
        {
            this.DrawQuestionSkin(in f, in panel, pointerDown);
        }
    }

    public void DrawGeometry(in WindowFrame f, in RectangleF panel)
    {
        if (_story.Step == QuestStoryStep.Scene)
        {
            RectangleF portrait = QuestWindowLayout.Portrait(in panel);
            _speaker.DrawGeometry(in f, _story.Page.Speaker, in portrait);
        }
        else
        {
            RectangleF portrait = QuestWindowLayout.AskPortrait(in panel);
            _speaker.DrawGeometry(in f, this.Asker, in portrait);
        }
    }

    public void DrawText(in WindowFrame f, in RectangleF panel, bool pointerDown)
    {
        if (_story.Step == QuestStoryStep.Scene)
        {
            this.DrawSceneText(in f, in panel, pointerDown);
        }
        else
        {
            this.DrawQuestionText(in f, in panel, pointerDown);
        }
    }

    private int Asker => QuestScenes.ArchetypeOf(_story.Quest?.Speaker ?? string.Empty);

    private void DrawSceneSkin(in WindowFrame f, in RectangleF panel, bool pointerDown)
    {
        int speaker = _story.Page.Speaker;
        if (speaker != 0)
        {
            RectangleF portrait = QuestWindowLayout.Portrait(in panel);
            QuestSpeaker.DrawSkin(in f, in portrait);
        }

        QuestScenePage page = _story.Page;
        RectangleF body = SceneBody(in panel, in page);
        QuestProseKey key = new(_story.Page.TextKey, _story.Page.More, null, GameText.Current.Version, QuestProse.TextWidth(in body), f.Font);
        if (_prose.Begin(in key))
        {
            _prose.Add(QuestLetter.Words(_story.Page.TextKey), UiPalette.TextPrimary);
            foreach (string more in _story.Page.More.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                _prose.Add(QuestLetter.Words(more), UiPalette.TextPrimary);
            }
        }

        _prose.Fit(in body);
        _prose.DrawSkin(f.SpriteBatch, f.Skin, in body, f.Mouse, pointerDown);

        RectangleF next = QuestWindowLayout.Primary(in panel);
        UiButton.Draw(f.SpriteBatch, f.Skin, in next, UiButtonKind.Primary, UiButton.Resolve(in next, f.Mouse, pointerDown));
        RectangleF pass = QuestWindowLayout.Skip(in panel);
        UiButton.Draw(f.SpriteBatch, f.Skin, in pass, UiButtonKind.Secondary, UiButton.Resolve(in pass, f.Mouse, pointerDown));
    }

    private void DrawSceneText(in WindowFrame f, in RectangleF panel, bool pointerDown)
    {
        int speaker = _story.Page.Speaker;
        RectangleF words = QuestWindowLayout.Words(in panel, speaker != 0);
        if (speaker != 0)
        {
            UiText.DrawTruncatedOutlinedString(
                f.SpriteBatch, f.Font, _speaker.Name(speaker), new Vector2(words.X, words.Y), words.Width, UiPalette.TextWarm, UiPalette.TextOutline,
                UiMetrics.TitleScale);
        }

        QuestScenePage page = _story.Page;
        RectangleF body = SceneBody(in panel, in page);
        _prose.DrawText(f.SpriteBatch, in body);

        RectangleF goal = QuestWindowLayout.Goal(in panel);
        string number = _number.Get(
            (_story.PageNumber + 1, _story.PageCount, GameText.Current.Version),
            static k => GameText.Format("quest.scene.page", new TextArg("page", k.Page), new TextArg("pages", k.Pages)));
        // A single page, such as the ending letter, is not numbered.
        if (_story.PageCount > 1)
        {
            float width = f.Font.MeasureString(number, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            f.SpriteBatch.DrawOutlinedString(
                f.Font, number, new Vector2(goal.Right - width, goal.Y), UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }

        RectangleF next = QuestWindowLayout.Primary(in panel);
        string label = GameText.Get(_story.IsLastPage && _story.Occasion == QuestStoryOccasion.Reading ? "quest.scene.done" : "quest.scene.next");
        UiButton.DrawLabel(f.SpriteBatch, f.Font, label, in next, UiButton.Resolve(in next, f.Mouse, pointerDown));
        RectangleF pass = QuestWindowLayout.Skip(in panel);
        string passLabel = _pass.Get(
            (GameText.KeyName(GameAction.Drop), GameText.Current.Version),
            static k => GameText.Format("quest.scene.pass", new TextArg("key", k.Key)));
        UiButton.DrawLabel(f.SpriteBatch, f.Font, passLabel, in pass, UiButton.Resolve(in pass, f.Mouse, pointerDown), UiMetrics.CaptionScale);
    }

    private void DrawQuestionSkin(in WindowFrame f, in RectangleF panel, bool pointerDown)
    {
        if (this.Asker != 0)
        {
            RectangleF portrait = QuestWindowLayout.AskPortrait(in panel);
            QuestSpeaker.DrawSkin(in f, in portrait);
        }

        RectangleF ask = QuestWindowLayout.Ask(in panel);
        RectangleF body = AskBody(in ask);
        // Picking builds a key, so it is done when the question changes and not on each frame.
        (QuestDefinition?, QuestAnswers, int) asked = (_story.Quest, _story.Answers, GameText.Current.Version);
        if (_asked != asked)
        {
            _asked = asked;
            _askKey = this.Find(".ask");
        }

        string? askKey = _askKey;
        QuestProseKey key = new(askKey, null, null, GameText.Current.Version, QuestProse.TextWidth(in body), f.Font);
        if (_prose.Begin(in key) && askKey is not null)
        {
            _prose.Add(QuestLetter.Words(askKey), UiPalette.TextPrimary);
        }

        _prose.Fit(in body);
        _prose.DrawSkin(f.SpriteBatch, f.Skin, in body, f.Mouse, pointerDown);

        for (int i = 0; i < _options.Length; i++)
        {
            RectangleF option = QuestWindowLayout.Option(in panel, i);
            bool picked = _story.Picked == i + 1;
            bool hovered = f.Mouse is { } point && option.Contains(point);
            f.Skin.DrawFill(f.SpriteBatch, in option, picked || hovered ? UiPalette.ButtonHoverFill : UiPalette.GlassCell);
            if (picked)
            {
                RectangleF bar = new(option.X, option.Y, 3f, option.Height);
                f.Skin.DrawFill(f.SpriteBatch, in bar, UiPalette.Ember);
            }
        }

        if (_story.Picked != 0)
        {
            RectangleF confirm = QuestWindowLayout.Primary(in panel);
            UiButton.Draw(f.SpriteBatch, f.Skin, in confirm, UiButtonKind.Primary, UiButton.Resolve(in confirm, f.Mouse, pointerDown));
            RectangleF back = QuestWindowLayout.Skip(in panel);
            UiButton.Draw(f.SpriteBatch, f.Skin, in back, UiButtonKind.Secondary, UiButton.Resolve(in back, f.Mouse, pointerDown));
        }
    }

    private void DrawQuestionText(in WindowFrame f, in RectangleF panel, bool pointerDown)
    {
        RectangleF ask = QuestWindowLayout.Ask(in panel);
        if (this.Asker != 0)
        {
            UiText.DrawTruncatedOutlinedString(
                f.SpriteBatch, f.Font, _speaker.Name(this.Asker), new Vector2(ask.X, ask.Y), ask.Width, UiPalette.EmberLight, UiPalette.TextOutline,
                UiMetrics.CaptionScale);
        }

        RectangleF body = AskBody(in ask);
        _prose.DrawText(f.SpriteBatch, in body);

        for (int i = 0; i < _options.Length; i++)
        {
            this.DrawOption(in f, QuestWindowLayout.Option(in panel, i), i);
        }

        if (_story.Picked != 0)
        {
            RectangleF confirm = QuestWindowLayout.Primary(in panel);
            UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("quest.choice.confirm"), in confirm, UiButton.Resolve(in confirm, f.Mouse, pointerDown));
            RectangleF back = QuestWindowLayout.Skip(in panel);
            UiButton.DrawLabel(
                f.SpriteBatch, f.Font, GameText.Get("quest.choice.back"), in back, UiButton.Resolve(in back, f.Mouse, pointerDown), UiMetrics.CaptionScale);
        }
    }

    // What the option says and, under it, what it leads to.
    private void DrawOption(in WindowFrame f, in RectangleF option, int index)
    {
        OptionText text = _options[index];
        QuestAnswers answers = _story.Answers;
        int version = GameText.Current.Version;
        if (text.Quest != _story.Quest || text.Answers != answers || text.Version != version)
        {
            string suffix = index == 0 ? ".1" : ".2";
            text.Quest = _story.Quest;
            text.Answers = answers;
            text.Version = version;
            text.Label = this.Find(suffix) is { } label ? QuestLetter.Words(label) : string.Empty;
            text.Leads = this.Find(suffix + ".leads") is { } leads ? QuestLetter.Words(leads) : string.Empty;
        }

        float inner = option.Width - (UiMetrics.CardInset * 2f);
        TextLayoutOptions wrap = new(inner, wordWrap: true);
        Vector2 at = new(option.X + UiMetrics.CardInset, option.Y + UiMetrics.Space2);
        f.SpriteBatch.DrawOutlinedString(f.Font, text.Label, at, wrap, UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.BodyScale);
        float height = f.Font.MeasureString(text.Label, inner, wordWrap: true, UiMetrics.BodyScale).Height;
        at.Y += MathF.Ceiling(height) + UiMetrics.Space1;
        f.SpriteBatch.DrawOutlinedString(f.Font, text.Leads, at, wrap, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    // The picked key of the question's words, or null.
    private string? Find(string suffix) => _story.Quest is { } quest
        ? QuestText.Pick("quest.choice." + QuestText.ChoiceId(quest.Choice) + suffix, _story.Answers)
        : null;

    /// <summary>
    /// The words of a scene's page. A letter, which is more than one paragraph, has no page number under it and runs down to
    /// the button.
    /// </summary>
    public static RectangleF SceneBody(in RectangleF panel, in QuestScenePage page)
    {
        bool spoken = page.Speaker != 0;
        RectangleF body = QuestWindowLayout.Body(in panel, spoken, byline: spoken);
        return page.More.Length == 0
            ? body
            : new RectangleF(body.X, body.Y, body.Width, QuestWindowLayout.Primary(in panel).Y - UiMetrics.Space2 - body.Y);
    }

    /// <summary>The question's words, under the name of who asks.</summary>
    public static RectangleF AskBody(in RectangleF ask) => new(ask.X, ask.Y + QuestWindowLayout.BylineH, ask.Width, ask.Height - QuestWindowLayout.BylineH);

    private sealed class OptionText
    {
        public QuestDefinition? Quest;
        public QuestAnswers Answers;
        public int Version = -1;
        public string Label = string.Empty;
        public string Leads = string.Empty;
    }
}
