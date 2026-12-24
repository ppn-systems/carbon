// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>The tracker of the current quest (ADR-107 D6): its title, its goal with progress, and the book's key.</summary>
internal sealed class QuestTrackerWidget
{
    public const float Height = 70f;

    private const float Width = HudLayout.CardColumnWidth;
    private const float MarginRight = 14f;
    private const float TextScale = 0.82f;

    private readonly CachedLabel<(string Id, int Version)> _title = new();
    private readonly CachedLabel<(string Id, QuestGoalKind Kind, int Count, long Progress, bool Accepted, int Version)> _goal = new();
    private readonly CachedLabel<(int Key, int Version)> _hint = new();

    /// <summary>Gets the card.</summary>
    public static RectangleF Rect(int viewportWidth, float top) => new(viewportWidth - Width - MarginRight, top, Width, Height);

    /// <summary>Gets whether the tracker takes its place in the right-hand column.</summary>
    public static bool IsShown(IWorldQuestView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        QuestView view = world.Quest;
        return view.Received && view.Tracked && view.Completed < world.Quests.Count;
    }

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldReadModel world, int viewportWidth, float top)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        if (!IsShown(world))
        {
            return;
        }

        ColorRgba border = IsReady(world) ? UiPalette.ConfirmBorder : UiPalette.TextWarm;
        skin.DrawCard(spriteBatch, Rect(viewportWidth, top), border, bodyAlpha: 218);
    }

    public static void DrawGeometry(GeometryBatch geometryBatch, IWorldReadModel world, int viewportWidth, float top)
    {
        ArgumentNullException.ThrowIfNull(geometryBatch);
        if (!IsShown(world))
        {
            return;
        }

        ColorRgba accent = IsReady(world) ? UiPalette.ConfirmBorder : UiPalette.TextWarm;
        geometryBatch.FillRectangle(new RectangleF(viewportWidth - Width - MarginRight + 3f, top + 6f, 3f, Height - 12f), accent);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldQuestView world, int viewportWidth, float top)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (!IsShown(world))
        {
            return;
        }

        (string title, string goal, string hint) = this.Refresh(world);
        float x = viewportWidth - Width - MarginRight + 14f;
        float width = Width - 24f;
        ColorRgba outline = UiPalette.TextOutline;
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, title, new Vector2(x, top + 6f), width, UiPalette.TextWarm, outline, TextScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, goal, new Vector2(x, top + 26f), width, IsReady(world) ? UiPalette.ConfirmBorder : UiPalette.TextPrimary, outline, TextScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, hint, new Vector2(x, top + 48f), width, UiPalette.TextMuted, outline, TextScale);
    }

    /// <summary>Gets the three lines of the accepted or offered quest, formatted again only when they change.</summary>
    internal (string Title, string Goal, string Hint) Refresh(IWorldQuestView world)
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

        string hint = _hint.Get(
            (((int)ControlBindings.Quests.Key * 2) + (IsReady(world) ? 1 : 0), version),
            static k => GameText.Format((k.Key & 1) == 1 ? "quest.hint_ready" : "quest.key_hint", new TextArg("key", GameText.Get(ControlBindings.Quests.KeyLabel))));
        return (title, goal, hint);
    }

    private static bool IsReady(IWorldQuestView world)
    {
        QuestView view = world.Quest;
        return view.Accepted && view.Completed < world.Quests.Count &&
            world.Quests[view.Completed] is { Kind: not QuestGoalKind.Talk } quest && view.Progress >= quest.Count;
    }
}
