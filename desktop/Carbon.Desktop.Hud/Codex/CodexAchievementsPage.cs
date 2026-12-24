// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Achievements;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>
/// The achievements tab (ADR-108): the six groups with how many are earned on the left, the achievements of the
/// selected group with their progress on the right, and the title shown beside the name.
/// </summary>
internal sealed class CodexAchievementsPage
{
    /// <summary>Number of groups on the left.</summary>
    public const int Groups = 6;

    /// <summary>Most achievements one group lists.</summary>
    public const int VisibleRows = 9;

    private const float ReopenSeconds = 0.5f;

    private static readonly string[] s_groupKeys =
    [
        "codex.achievements.group.combat",
        "codex.achievements.group.exploration",
        "codex.achievements.group.crafting",
        "codex.achievements.group.life",
        "codex.achievements.group.social",
        "codex.achievements.group.challenge",
    ];

    private readonly AchievementDefinition?[] _rows = new AchievementDefinition?[VisibleRows];
    private readonly CachedLabel<(string Id, int Version)>[] _names = CachedLabel<(string Id, int Version)>.Rows(VisibleRows);
    private readonly CachedLabel<(string Id, uint Count, int Version)>[] _progress = CachedLabel<(string Id, uint Count, int Version)>.Rows(VisibleRows);
    private readonly CachedLabel<(int Group, int Earned, int Total, int Version)>[] _groups =
        CachedLabel<(int Group, int Earned, int Total, int Version)>.Rows(Groups);
    private readonly CachedLabel<(string Title, int Version)> _current = new();
    private readonly int[] _earnedByGroup = new int[Groups];
    private readonly int[] _totalByGroup = new int[Groups];
    private AchievementView _view = AchievementView.Empty;
    private AchievementCatalog _catalog = AchievementCatalog.Embedded;
    private readonly Func<(string Id, uint Count, int Version), string> _formatProgress;
    private float _lastPrepared = float.NegativeInfinity;

    public CodexAchievementsPage() => _formatProgress = this.FormatProgress;

    /// <summary>Reads the progress; asks the server for it when the tab has just opened.</summary>
    public void Prepare(IWorldReadModel world, CodexModalState state, float animTime)
    {
        if (MathF.Abs(animTime - _lastPrepared) > ReopenSeconds && world is IAchievementSession session)
        {
            session.RefreshAchievements();
        }

        _lastPrepared = animTime;
        this.Read(world, state);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexModalLayout layout, CodexModalState state, Vector2? mouse, bool pointerDown)
    {
        for (int g = 0; g < Groups; g++)
        {
            RectangleF rect = layout.GetAchievementGroupRect(g);
            CodexModalWidget.DrawToggle(spriteBatch, skin, in rect, (int)state.SelectedAchievementGroup == g, mouse, pointerDown);
        }

        RectangleF none = layout.GetNoTitleRect();
        UiButton.Draw(spriteBatch, skin, in none, UiButtonKind.Secondary, UiButton.Resolve(in none, mouse, pointerDown, _view.TitleId.Length > 0));

        for (int i = 0; i < VisibleRows; i++)
        {
            if (_rows[i] is not { } row)
            {
                continue;
            }

            RectangleF rect = layout.GetAchievementRowRect(i);
            bool earned = _view.Earned.Contains(row.Id);
            skin.DrawInset(spriteBatch, rect, UiPalette.GlassCell, earned ? UiPalette.BorderActive : default);

            float barW = ProgressWidth(in layout, i, row);
            float done = earned ? 1f : Math.Clamp((float)_view.Count(row.Counter) / row.Goal, 0f, 1f);
            RectangleF track = new(rect.X + (8f * layout.Scale), rect.Bottom - (7f * layout.Scale), barW, 3f * layout.Scale);
            skin.DrawFill(spriteBatch, in track, UiPalette.GaugeTrack);
            skin.DrawFill(spriteBatch, new RectangleF(track.X, track.Y, MathF.Round(track.Width * done), track.Height), earned ? UiPalette.ConfirmBorder : UiPalette.Ember);

            if (earned && row.Title.Length > 0)
            {
                RectangleF use = layout.GetUseTitleRect(i);
                UiButton.Draw(spriteBatch, skin, in use, UiButtonKind.Primary, UiButton.Resolve(in use, mouse, pointerDown, _view.TitleId != row.Title));
            }
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in CodexModalLayout layout, Vector2? mouse, bool pointerDown)
    {
        float s = layout.Scale;
        int version = GameText.Current.Version;
        ColorRgba outline = UiPalette.TextOutline;

        for (int g = 0; g < Groups; g++)
        {
            RectangleF rect = layout.GetAchievementGroupRect(g);
            string label = _groups[g].Get(
                (g, _earnedByGroup[g], _totalByGroup[g], version),
                static k => GameText.Format(s_groupKeys[k.Group], new TextArg("earned", k.Earned), new TextArg("total", k.Total)));
            UiButton.DrawLabel(spriteBatch, font, label, in rect, UiButton.Resolve(in rect, mouse, pointerDown));
        }

        RectangleF none = layout.GetNoTitleRect();
        string current = _current.Get(
            (_view.TitleId, version),
            static k => k.Title.Length > 0
                ? GameText.Format("codex.achievements.current_title", new TextArg("title", AchievementText.Title(k.Title)))
                : GameText.Get("codex.achievements.no_title"));
        spriteBatch.DrawOutlinedString(font, current, new Vector2(none.X, none.Y - (24f * s)), UiPalette.TextWarm, outline, 1, UiMetrics.BodyScale);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("codex.achievements.clear_title"), in none, UiButton.Resolve(in none, mouse, pointerDown, _view.TitleId.Length > 0));

        for (int i = 0; i < VisibleRows; i++)
        {
            if (_rows[i] is not { } row)
            {
                continue;
            }

            RectangleF rect = layout.GetAchievementRowRect(i);
            bool earned = _view.Earned.Contains(row.Id);
            string name = _names[i].Get((row.Id, version), static k => AchievementText.Name(k.Id));
            spriteBatch.DrawOutlinedString(font, name, new Vector2(rect.X + (8f * s), rect.Y + (5f * s)), earned ? UiPalette.TextWarm : UiPalette.TextPrimary, outline, 1, UiMetrics.BodyScale);

            uint count = earned ? row.Goal : Math.Min(_view.Count(row.Counter), row.Goal);
            string progress = _progress[i].Get((row.Id, count, version), _formatProgress);
            // The count leads the line, so a long title is what gives way to the title button.
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, progress, new Vector2(rect.X + (8f * s), rect.Y + (23f * s)), ProgressWidth(in layout, i, row), UiPalette.TextMuted, outline, UiMetrics.BodyScale);

            if (earned && row.Title.Length > 0)
            {
                RectangleF use = layout.GetUseTitleRect(i);
                bool shown = _view.TitleId == row.Title;
                UiButton.DrawLabel(spriteBatch, font, GameText.Get(shown ? "codex.achievements.title_shown" : "codex.achievements.use_title"), in use, UiButton.Resolve(in use, mouse, pointerDown, !shown));
            }
        }
    }

    /// <summary>Width of a row's progress line and bar: a titled row keeps the room of its title button free.</summary>
    internal static float ProgressWidth(in CodexModalLayout layout, int index, AchievementDefinition row) =>
        layout.GetAchievementRowRect(index).Width - (16f * layout.Scale)
        - (row.Title.Length > 0 ? layout.GetUseTitleRect(index).Width + (8f * layout.Scale) : 0f);

    public void HandleClick(Vector2 mousePos, in CodexModalLayout layout, CodexModalState state, IWorldReadModel world)
    {
        for (int g = 0; g < Groups; g++)
        {
            if (layout.GetAchievementGroupRect(g).Contains(mousePos))
            {
                state.SelectedAchievementGroup = (AchievementGroup)g;
                return;
            }
        }

        if (world is not IAchievementSession session)
        {
            return;
        }

        this.Read(world, state);
        if (layout.GetNoTitleRect().Contains(mousePos))
        {
            session.SelectTitle(string.Empty);
            return;
        }

        for (int i = 0; i < VisibleRows; i++)
        {
            if (_rows[i] is { Title.Length: > 0 } row && _view.Earned.Contains(row.Id) && layout.GetUseTitleRect(i).Contains(mousePos))
            {
                session.SelectTitle(row.Title);
                return;
            }
        }
    }

    private string FormatProgress((string Id, uint Count, int Version) key)
    {
        AchievementCatalog catalog = _catalog;
        int index = catalog.IndexOf(key.Id);
        if (index < 0)
        {
            return string.Empty;
        }

        AchievementDefinition definition = catalog.Achievements[index];
        string text = GameText.Format(
            "achievement.counter." + AchievementText.CounterKey(definition.Counter),
            new TextArg("count", key.Count),
            new TextArg("goal", definition.Goal));
        return definition.Title.Length > 0
            ? GameText.Format("codex.achievements.grants_title", new TextArg("progress", text), new TextArg("title", AchievementText.Title(definition.Title)))
            : text;
    }

    private void Read(IWorldReadModel world, CodexModalState state)
    {
        _view = world.Achievements;
        _catalog = world.AchievementCatalog;
        Array.Clear(_rows);
        Array.Clear(_earnedByGroup);
        Array.Clear(_totalByGroup);
        int row = 0;
        int total = _catalog.Achievements.Count;
        for (int i = 0; i < total; i++)
        {
            AchievementDefinition definition = _catalog.Achievements[i];
            int group = (int)definition.Group;
            _totalByGroup[group]++;
            if (_view.Earned.Contains(definition.Id))
            {
                _earnedByGroup[group]++;
            }

            if (definition.Group == state.SelectedAchievementGroup && row < VisibleRows)
            {
                _rows[row++] = definition;
            }
        }
    }
}
