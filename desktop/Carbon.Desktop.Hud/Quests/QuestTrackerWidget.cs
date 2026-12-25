// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>
/// The card of the current quest (ADR-107 D6): a bar down its left side (brass, green when ready), the title on up to two
/// lines beside the book's key, the goal on up to two lines with the word for handing in after it, and, for a counted
/// goal, its progress bar.
/// </summary>
internal sealed class QuestTrackerWidget
{
    /// <summary>The tallest the card gets: a two-line title and goal, the word on its own line and the bar.</summary>
    public const float MaxHeight = TitleTop + (2f * LineHeight) + GoalGap + (3f * LineHeight) + BarHeight + 9f;

    private const float Padding = 10f;
    private const float TitleTop = 7f;
    private const float GoalGap = 2f;
    private const float WordGap = 8f;
    private const float LineHeight = 17f;
    private const float BarHeight = 4f;
    private const float CapHeight = 16f;

    private readonly CachedLabel<(string Id, int Version)> _title = new();
    private readonly CachedLabel<(string Id, QuestGoalKind Kind, int Count, long Progress, bool Accepted, int Version)> _goal = new();
    private readonly CachedLabel<(int Key, int Version)> _turnIn = new();
    private readonly HudTwoLineText _titleLines = new();
    private readonly HudTwoLineText _goalLines = new();
    private string _key = string.Empty;
    private string _turnInText = string.Empty;
    private float _capWidth;
    private float _turnInWidth;
    private float _progress = -1f;
    private float _goalTop;
    private bool _wordOnItsOwnLine;
    private bool _ready;

    /// <summary>Gets the card's height as last prepared; 0 while it does not show.</summary>
    public float Height { get; private set; }

    /// <summary>Gets the card.</summary>
    public static RectangleF Rect(int viewportWidth, float top, float height = MaxHeight) => HudColumnLayout.GetCardRect(viewportWidth, top, height);

    /// <summary>Gets whether the tracker takes its place in the right-hand column.</summary>
    public static bool IsShown(IWorldQuestView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        QuestView view = world.Quest;
        return view.Received && view.Tracked && view.Completed < world.Quests.Count;
    }

    /// <summary>Formats and lays out this frame's card.</summary>
    public void Prepare(IWorldQuestView world, BitmapFont font)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(font);
        if (!IsShown(world))
        {
            this.Height = 0f;
            return;
        }

        (string title, string goal) = this.Refresh(world);
        QuestView view = world.Quest;
        QuestDefinition quest = world.Quests[view.Completed];
        _ready = IsReady(world);
        _progress = view.Accepted && quest.Kind != QuestGoalKind.Talk && quest.Count > 0
            ? Math.Clamp((float)view.Progress / quest.Count, 0f, 1f)
            : -1f;
        _key = GameText.KeyName(GameAction.Quests);
        _capWidth = MathF.Max(CapHeight, MathF.Ceiling(font.MeasureString(_key, scale: UiMetrics.CaptionScale).Width) + 10f);
        _turnInText = _ready ? _turnIn.Get((0, GameText.Current.Version), static _ => GameText.Get("quest.turn_in")) : string.Empty;
        _turnInWidth = _ready ? MathF.Ceiling(font.MeasureString(_turnInText, scale: UiMetrics.CaptionScale).Width) : 0f;
        _titleLines.Fit(font, title, TitleWidth(_capWidth), UiMetrics.BodyScale, keepCompany: true);
        _goalLines.Fit(font, goal, TextWidth, UiMetrics.BodyScale);
        _goalTop = TitleTop + (_titleLines.Lines * LineHeight) + GoalGap;
        _wordOnItsOwnLine = _ready && !WordFitsAfter(font, _goalLines.Lines > 1 ? _goalLines.Second : _goalLines.First, _turnInWidth);
        this.Height = _goalTop + ((_goalLines.Lines + (_wordOnItsOwnLine ? 1 : 0)) * LineHeight) + (_progress >= 0f ? BarHeight + 9f : 5f);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldQuestView world, int viewportWidth, float top)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        if (!IsShown(world) || this.Height <= 0f)
        {
            return;
        }

        RectangleF card = Rect(viewportWidth, top, this.Height);
        ColorRgba accent = _ready ? HudCardColors.Good : HudCardColors.Brass;
        HudPlate.Draw(spriteBatch, skin, in card, edge: accent);
        RectangleF cap = this.CapRect(in card);
        skin.DrawFill(spriteBatch, in cap, UiPalette.SlotFill);
        skin.DrawOutline(spriteBatch, in cap, UiPalette.Hairline);
        if (_progress >= 0f)
        {
            RectangleF track = new(card.X + Padding, card.Bottom - BarHeight - 6f, card.Width - (Padding * 2f), BarHeight);
            skin.DrawFill(spriteBatch, in track, HudCardColors.Track);
            skin.DrawFill(spriteBatch, track with { Width = MathF.Round(track.Width * _progress) }, accent);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldQuestView world, int viewportWidth, float top)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (!IsShown(world) || this.Height <= 0f)
        {
            return;
        }

        RectangleF card = Rect(viewportWidth, top, this.Height);
        float x = card.X + Padding;
        float width = TextWidth;
        ColorRgba outline = UiPalette.TextOutline;
        float titleWidth = TitleWidth(_capWidth);
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, _titleLines.First, new Vector2(x, card.Y + TitleTop), titleWidth, HudCardColors.Brass, outline, UiMetrics.BodyScale);
        if (_titleLines.Lines > 1)
        {
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, _titleLines.Second, new Vector2(x, card.Y + TitleTop + LineHeight), titleWidth, HudCardColors.Brass, outline, UiMetrics.BodyScale);
        }

        RectangleF cap = this.CapRect(in card);
        UiText.DrawCenteredText(spriteBatch, font, _key, in cap, UiPalette.TextPrimary, outline, UiMetrics.CaptionScale);
        ColorRgba goalColor = _ready ? HudCardColors.Good : UiPalette.TextPrimary;
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, _goalLines.First, new Vector2(x, card.Y + _goalTop), width, goalColor, outline, UiMetrics.BodyScale);
        if (_goalLines.Lines > 1)
        {
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, _goalLines.Second, new Vector2(x, card.Y + _goalTop + LineHeight), width, goalColor, outline, UiMetrics.BodyScale);
        }

        if (_ready)
        {
            int line = _goalLines.Lines - (_wordOnItsOwnLine ? 0 : 1);
            spriteBatch.DrawOutlinedString(font, _turnInText, new Vector2(x + width - _turnInWidth, card.Y + _goalTop + (line * LineHeight) + 1f), HudCardColors.Brass, outline, 1, UiMetrics.CaptionScale);
        }
    }

    /// <summary>Gets the room of the card's goal lines.</summary>
    internal static float TextWidth => HudColumnLayout.ColumnWidth - (Padding * 2f);

    /// <summary>Gets the room of the title's lines, beside the key cap of <paramref name="capWidth"/>.</summary>
    internal static float TitleWidth(float capWidth) => TextWidth - capWidth - 6f;

    private static bool WordFitsAfter(BitmapFont font, string goalLine, float wordWidth) =>
        font.MeasureString(goalLine, scale: UiMetrics.BodyScale).Width + WordGap + wordWidth <= TextWidth;

    /// <summary>Gets the two texts of the accepted or offered quest, formatted again only when they change.</summary>
    internal (string Title, string Goal) Refresh(IWorldQuestView world)
    {
        QuestView view = world.Quest;
        QuestDefinition quest = world.Quests[view.Completed];
        int version = GameText.Current.Version;

        // Static lambdas: a capturing one allocates on every frame, also when the label is unchanged.
        string title = _title.Get((quest.Id, version), static k => GameText.Get("quest." + k.Id + ".title"));
        string goal = _goal.Get(
            (quest.Id, quest.Kind, quest.Count, view.Progress, view.Accepted, version),
            static k => !k.Accepted
                ? GameText.Get("quest.not_accepted")
                : k.Kind == QuestGoalKind.Talk
                    ? GameText.Get("quest." + k.Id + ".goal")
                    : GameText.Format("quest.progress", new TextArg("progress", (int)k.Progress), new TextArg("count", k.Count)) +
                        "  " + GameText.Get("quest." + k.Id + ".goal"));
        return (title, goal);
    }

    private RectangleF CapRect(in RectangleF card) => new(card.Right - Padding - _capWidth, card.Y + TitleTop - 1f, _capWidth, CapHeight);

    private static bool IsReady(IWorldQuestView world)
    {
        QuestView view = world.Quest;
        return view.Accepted && view.Completed < world.Quests.Count &&
            world.Quests[view.Completed] is { Kind: not QuestGoalKind.Talk } quest && view.Progress >= quest.Count;
    }
}
