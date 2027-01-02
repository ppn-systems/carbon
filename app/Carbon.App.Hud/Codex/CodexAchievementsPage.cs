// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Labels;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Achievements;

namespace Carbon.App.Hud.Codex;

/// <summary>
/// The achievements tab (ADR-108): the seven groups with how many are earned on the left, the achievements of the
/// selected group with their progress on the right, and the title shown beside the name.
/// </summary>
internal sealed class CodexAchievementsPage : ICodexPage
{
    /// <summary>Number of groups on the left.</summary>
    public const int Groups = 7;

    private const float ReopenSeconds = 0.5f;
    private const int Cached = 16;
    private const float OpenMedalOpacity = 0.3f;

    private static readonly string[] s_groupKeys =
    [
        "codex.achievements.group.combat",
        "codex.achievements.group.exploration",
        "codex.achievements.group.crafting",
        "codex.achievements.group.life",
        "codex.achievements.group.social",
        "codex.achievements.group.challenge",
        "codex.achievements.group.underworld",
    ];

    private readonly List<AchievementDefinition> _rows = new(Cached);
    private readonly UiScrollBar _bar = new();
    private readonly CachedLabel<(string Id, int Version)>[] _names = CachedLabel<(string Id, int Version)>.Rows(Cached);
    private readonly CachedLabel<(string Id, uint Count, bool Earned, int Version)>[] _progress = CachedLabel<(string Id, uint Count, bool Earned, int Version)>.Rows(Cached);
    private readonly CachedLabel<(int Group, int Earned, int Total, int Version)>[] _groups =
        CachedLabel<(int Group, int Earned, int Total, int Version)>.Rows(Groups);
    private readonly CachedLabel<(string Title, int Version)> _current = new();
    private readonly int[] _earnedByGroup = new int[Groups];
    private readonly int[] _totalByGroup = new int[Groups];
    private AchievementView _view = AchievementView.Empty;
    private AchievementCatalog _catalog = AchievementCatalog.Embedded;
    private readonly Func<(string Id, uint Count, bool Earned, int Version), string> _formatProgress;
    private float _lastPrepared = float.NegativeInfinity;
    private AchievementGroup _shownGroup;

    private readonly IAchievementSession _achievements;

    public CodexAchievementsPage(IAchievementSession achievements)
    {
        _achievements = achievements;
        _formatProgress = this.FormatProgress;
    }

    /// <summary>Reads the progress; asks the server for it when the tab has just opened.</summary>
    public void Prepare(in CodexFrame frame)
    {
        if (MathF.Abs(frame.Time - _lastPrepared) > ReopenSeconds)
        {
            _achievements.RefreshAchievements();
        }

        _lastPrepared = frame.Time;
        this.Read(frame.Layout, frame.State);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexAchievementsLayout layout = new(frame.Layout);
        CodexModalState state = frame.State;
        for (int g = 0; g < Groups; g++)
        {
            RectangleF rect = layout.GroupRect(g);
            UiRow.Draw(spriteBatch, skin, in rect, Over(rect, frame.Mouse), (int)state.SelectedAchievementGroup == g);
            RectangleF share = new(rect.X, rect.Bottom - CodexAchievementsLayout.GroupGauge, rect.Width, CodexAchievementsLayout.GroupGauge);
            UiGauge.Draw(spriteBatch, skin, in share, _totalByGroup[g] == 0 ? 0f : (float)_earnedByGroup[g] / _totalByGroup[g], UiPalette.Ember);
        }

        RectangleF none = layout.ClearTitleRect;
        UiButton.Draw(spriteBatch, skin, in none, UiButtonKind.Secondary, UiButton.Resolve(in none, frame.Mouse, frame.PointerDown, _view.TitleId.Length > 0));

        UiRowList rows = layout.Rows(state.AchievementScroll);
        for (int i = state.AchievementScroll.First; rows.TryGetRect(i, out RectangleF rect); i++)
        {
            AchievementDefinition row = _rows[i];
            bool earned = _view.Earned.Contains(row.Id);
            bool shown = row.Title.Length > 0 && _view.TitleId == row.Title;
            UiRow.Draw(spriteBatch, skin, in rect, hover: false, chosen: shown);
            float done = earned ? 1f : Math.Clamp((float)_view.Count(row.Counter) / row.Goal, 0f, 1f);
            RectangleF gauge = layout.Gauge(in rect, earned && row.Title.Length > 0);
            UiGauge.Draw(spriteBatch, skin, in gauge, done, earned ? UiPalette.ConfirmBorder : UiPalette.Ember);

            if (earned && row.Title.Length > 0)
            {
                RectangleF use = layout.UseTitleRect(i - state.AchievementScroll.First);
                UiButton.Draw(spriteBatch, skin, in use, UiButtonKind.Secondary, UiButton.Resolve(in use, frame.Mouse, frame.PointerDown, !shown));
            }
        }

        _bar.Draw(spriteBatch, skin, layout.Track, state.AchievementScroll, frame.Mouse);
    }

    /// <summary>Draws a medal at the left of each row: in full once earned, faded until then.</summary>
    public void DrawGeometry(GeometryBatch batch, in CodexFrame frame)
    {
        CodexAchievementsLayout layout = new(frame.Layout);
        ScrollRange scroll = frame.State.AchievementScroll;
        UiRowList rows = layout.Rows(scroll);
        for (int i = scroll.First; rows.TryGetRect(i, out RectangleF rect); i++)
        {
            float opacity = _view.Earned.Contains(_rows[i].Id) ? 1f : OpenMedalOpacity;
            AchievementMedal.Draw(batch, CodexAchievementsLayout.MedalAt(in rect), opacity);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexAchievementsLayout layout = new(frame.Layout);
        CodexModalState state = frame.State;
        BitmapFont font = frame.Font;
        int version = GameText.Current.Version;

        for (int g = 0; g < Groups; g++)
        {
            RectangleF rect = layout.GroupRect(g);
            string label = _groups[g].Get(
                (g, _earnedByGroup[g], _totalByGroup[g], version),
                static k => GameText.Format(s_groupKeys[k.Group], new TextArg("earned", k.Earned), new TextArg("total", k.Total)));
            CodexText.Middle(spriteBatch, font, label, new RectangleF(rect.X + 12f, rect.Y, rect.Width - 20f, rect.Height), UiPalette.TextPrimary);
        }

        RectangleF none = layout.ClearTitleRect;
        string current = _current.Get(
            (_view.TitleId, version),
            static k => k.Title.Length > 0
                ? GameText.Format("codex.achievements.current_title", new TextArg("title", AchievementText.Title(k.Title)))
                : GameText.Get("codex.achievements.no_title"));
        CodexText.At(spriteBatch, font, current, none.X, none.Y - 26f, none.Width, UiPalette.TextWarm);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("codex.achievements.clear_title"), in none, UiButton.Resolve(in none, frame.Mouse, frame.PointerDown, _view.TitleId.Length > 0));

        UiRowList rows = layout.Rows(state.AchievementScroll);
        for (int i = state.AchievementScroll.First; rows.TryGetRect(i, out RectangleF rect); i++)
        {
            AchievementDefinition row = _rows[i];
            bool earned = _view.Earned.Contains(row.Id);
            float width = layout.ProgressWidth(earned && row.Title.Length > 0);
            string name = _names[i % Cached].Get((row.Id, version), static k => AchievementText.Name(k.Id));
            CodexText.At(spriteBatch, font, name, rect.X + CodexAchievementsLayout.MedalRoom, rect.Y + 5f, width, earned ? UiPalette.TextWarm : UiPalette.TextPrimary);

            uint count = earned ? row.Goal : Math.Min(_view.Count(row.Counter), row.Goal);
            // An earned title stands alone beside its button: the medal and the full gauge already tell the count.
            CodexText.At(
                spriteBatch, font, _progress[i % Cached].Get((row.Id, count, earned, version), _formatProgress),
                rect.X + CodexAchievementsLayout.MedalRoom, rect.Y + 23f, width, UiPalette.TextMuted);

            if (earned && row.Title.Length > 0)
            {
                RectangleF use = layout.UseTitleRect(i - state.AchievementScroll.First);
                bool shown = _view.TitleId == row.Title;
                UiButton.DrawLabel(
                    spriteBatch, font, GameText.Get(shown ? "codex.achievements.title_shown" : "codex.achievements.use_title"), in use,
                    UiButton.Resolve(in use, frame.Mouse, frame.PointerDown, !shown));
            }
        }
    }

    public void HandleClick(Vector2 point, in CodexModalLayout modal, CodexModalState state)
    {
        CodexAchievementsLayout layout = new(modal);
        for (int g = 0; g < Groups; g++)
        {
            if (layout.GroupRect(g).Contains(point))
            {
                state.SelectedAchievementGroup = (AchievementGroup)g;
                this.Read(modal, state);
                return;
            }
        }

        this.Read(modal, state);
        if (_bar.HandlePointer(layout.Track, state.AchievementScroll, point, pressed: true, down: true))
        {
            return;
        }

        if (layout.ClearTitleRect.Contains(point))
        {
            _achievements.SelectTitle(string.Empty);
            return;
        }

        int first = state.AchievementScroll.First;
        UiRowList rows = layout.Rows(state.AchievementScroll);
        for (int i = first; rows.TryGetRect(i, out _); i++)
        {
            if (_rows[i] is { Title.Length: > 0 } row && _view.Earned.Contains(row.Id) && layout.UseTitleRect(i - first).Contains(point))
            {
                _achievements.SelectTitle(row.Title);
                return;
            }
        }
    }

    public void Scroll(int rows, Vector2 point, in CodexModalLayout layout, CodexModalState state)
    {
        this.Read(layout, state);
        _ = state.AchievementScroll.Step(rows);
    }

    public void Drag(Vector2 point, bool down, in CodexModalLayout layout, CodexModalState state) =>
        _ = _bar.HandlePointer(new CodexAchievementsLayout(layout).Track, state.AchievementScroll, point, pressed: false, down);

    public void CollectFocus(FocusTargets targets, in CodexModalLayout modal, CodexModalState state)
    {
        CodexAchievementsLayout layout = new(modal);
        this.Read(modal, state);
        for (int g = 0; g < Groups; g++)
        {
            targets.Add(layout.GroupRect(g));
        }

        int first = state.AchievementScroll.First;
        UiRowList rows = layout.Rows(state.AchievementScroll);
        for (int i = first; rows.TryGetRect(i, out _); i++)
        {
            if (_rows[i].Title.Length > 0 && _view.Earned.Contains(_rows[i].Id))
            {
                targets.Add(layout.UseTitleRect(i - first));
            }
        }

        targets.Add(layout.ClearTitleRect);
    }

    private static bool Over(in RectangleF rect, Vector2? mouse) => mouse is { } point && rect.Contains(point);

    private string FormatProgress((string Id, uint Count, bool Earned, int Version) key)
    {
        AchievementCatalog catalog = _catalog;
        int index = catalog.IndexOf(key.Id);
        if (index < 0)
        {
            return string.Empty;
        }

        AchievementDefinition definition = catalog.Achievements[index];
        if (key.Earned && definition.Title.Length > 0)
        {
            return GameText.Format("codex.achievements.title_reward", new TextArg("title", AchievementText.Title(definition.Title)));
        }

        string text = GameText.Format(
            "achievement.counter." + AchievementText.CounterKey(definition.Counter),
            new TextArg("count", key.Count),
            new TextArg("goal", definition.Goal));
        return definition.Title.Length > 0
            ? GameText.Format("codex.achievements.grants_title", new TextArg("progress", text), new TextArg("title", AchievementText.Title(definition.Title)))
            : text;
    }

    private void Read(in CodexModalLayout modal, CodexModalState state)
    {
        if (state.SelectedAchievementGroup != _shownGroup)
        {
            _shownGroup = state.SelectedAchievementGroup;
            _ = state.AchievementScroll.MoveTo(0);
        }

        _view = _achievements.View;
        _catalog = _achievements.Catalog;
        _rows.Clear();
        Array.Clear(_earnedByGroup);
        Array.Clear(_totalByGroup);
        int total = _catalog.Achievements.Count;
        for (int i = 0; i < total; i++)
        {
            AchievementDefinition definition = _catalog.Achievements[i];
            bool earned = _view.Earned.Contains(definition.Id);
            if (!definition.IsListed(earned))
            {
                continue;
            }

            int group = (int)definition.Group;
            _totalByGroup[group]++;
            if (earned)
            {
                _earnedByGroup[group]++;
            }

            if (definition.Group == state.SelectedAchievementGroup)
            {
                _rows.Add(definition);
            }
        }

        new CodexAchievementsLayout(modal).Fit(state.AchievementScroll, _rows.Count);
    }
}
