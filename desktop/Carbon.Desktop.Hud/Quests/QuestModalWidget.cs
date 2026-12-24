// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>
/// The quest book (ADR-107 D6), also the elder's dialogue: the current quest's chapter, words, goal and reward, with
/// accept or turn in and the tracker switch.
/// </summary>
internal sealed class QuestModalWidget
{
    private readonly CachedLabel<(int Done, int Total, int Version)> _done = new();
    private readonly CachedLabel<(int Chapter, int Version)> _chapter = new();
    private readonly CachedLabel<(string Id, QuestGoalKind Kind, int Count, long Progress, int Version)> _goal = new();
    private readonly CachedLabel<(IWorldReadModel World, QuestDefinition Quest, int Items, int Version)> _reward = new();
    private readonly CachedLabel<(string Id, int Version)> _title = new();
    private readonly CachedLabel<(string Id, int Version)> _text = new();
    private readonly CachedLabel<(int Archetype, int Version)> _heading = new();

    /// <summary>Gets whether the accepted quest can be turned in from here.</summary>
    public static bool CanTurnIn(IWorldReadModel world, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(world);
        QuestView view = world.Quest;
        if (!view.Accepted || view.Completed >= world.Quests.Count)
        {
            return false;
        }

        QuestDefinition quest = world.Quests[view.Completed];
        return quest.Kind == QuestGoalKind.Talk ? npcNetworkId != 0UL : view.Progress >= quest.Count;
    }

    /// <summary>Gets whether there is a quest to accept.</summary>
    public static bool CanAccept(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        QuestView view = world.Quest;
        return view.Received && !view.Accepted && view.Completed < world.Quests.Count;
    }

    /// <summary>Gets whether the current quest needs other players and may be passed over.</summary>
    public static bool CanSkip(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        QuestView view = world.Quest;
        return view.Received && view.Completed < world.Quests.Count && world.Quests[view.Completed].CanSkip;
    }

    /// <summary>Draws the window on the shared night glass frame.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        ulong npcNetworkId,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown,
        bool askingToSkip)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(world);
        RectangleF panel = QuestWindowLayout.Panel(viewportWidth, viewportHeight);
        QuestView view = world.Quest;
        bool hasQuest = view.Received && view.Completed < world.Quests.Count;
        bool accept = CanAccept(world);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        RectangleF close = QuestWindowLayout.Close(in panel);
        UiWindowFrame.Draw(spriteBatch, skin, in panel, UiButton.Resolve(in close, mouse, pointerDown));
        RectangleF card = QuestWindowLayout.Card(in panel);
        UiSurface.DrawCard(spriteBatch, skin, in card);
        if (hasQuest)
        {
            bool canSkip = CanSkip(world);
            RectangleF primary = QuestWindowLayout.Primary(in panel, canSkip);
            bool enabled = accept || CanTurnIn(world, npcNetworkId);
            UiButton.Draw(spriteBatch, skin, in primary, UiButtonKind.Primary, UiButton.Resolve(in primary, mouse, pointerDown, enabled));
            RectangleF track = QuestWindowLayout.Track(in panel, canSkip);
            UiButton.Draw(spriteBatch, skin, in track, UiButtonKind.Primary, UiButton.Resolve(in track, mouse, pointerDown));
            if (canSkip)
            {
                RectangleF skip = QuestWindowLayout.Skip(in panel);
                UiButton.Draw(spriteBatch, skin, in skip, UiButtonKind.Primary, UiButton.Resolve(in skip, mouse, pointerDown));
            }
        }

        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawCloseGlyph(geometryBatch, in panel);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawText(spriteBatch, font, world, in panel, npcNetworkId, askingToSkip);
        spriteBatch.End();
    }

    /// <summary>Gets what the giver of a quest says, naming the keys it asks the player to press.</summary>
    internal static string BodyText(string questId) => GameText.Format(
        "quest." + questId + ".text",
        new TextArg("key", GameText.Get(ControlBindings.Interact.KeyLabel)),
        new TextArg("rest", GameText.Get(ControlBindings.Rest.KeyLabel)));

    private void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, in RectangleF panel, ulong npcNetworkId, bool askingToSkip)
    {
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        QuestView view = world.Quest;
        QuestCatalog quests = world.Quests;
        // Opened by talking to someone, the window is their dialogue and carries their name.
        int speaker = SpeakerOf(world, npcNetworkId);
        string heading = _heading.Get(
            (speaker, version),
            static k => k.Archetype == 0
                ? GameText.Get("quest.book_title")
                : GameText.Get(EntityNameKeys.NpcKey(NpcCatalog.Embedded.GetSpec((ushort)k.Archetype).Name)));
        UiWindowFrame.DrawTitle(spriteBatch, font, heading, panel.X + 16f, panel.Y, panel.Width - 80f);
        string done = _done.Get(
            (Math.Min(view.Completed, quests.Count), quests.Count, version),
            static k => GameText.Format("quest.completed_count", new TextArg("done", k.Done), new TextArg("total", k.Total)));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, done, new Vector2(panel.X + 20f, panel.Y + 50f), panel.Width - 40f, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);

        RectangleF card = QuestWindowLayout.Card(in panel);
        float x = card.X + 14f;
        float width = card.Width - 28f;
        if (!view.Received || view.Completed >= quests.Count)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(view.Received ? "quest.all_done" : "quest.loading"), in card, UiPalette.TextMuted, outline, UiMetrics.BodyScale);
            return;
        }

        QuestDefinition quest = quests[view.Completed];
        string chapter = _chapter.Get((quest.Chapter, version), static k => GameText.Get("quest.chapter." + k.Chapter.ToString(CultureInfo.InvariantCulture)));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, chapter, new Vector2(x, card.Y + 10f), width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        string title = _title.Get((quest.Id, version), static k => GameText.Get("quest." + k.Id + ".title"));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, title, new Vector2(x, card.Y + 30f), width, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
        // The first quest's words name the key that boards the balloon, the first night's the key that lies down.
        string text = _text.Get((quest.Id, version), static k => BodyText(k.Id));
        spriteBatch.DrawOutlinedString(font, text, new Vector2(x, card.Y + 58f), new TextLayoutOptions(maxWidth: width, wordWrap: true), UiPalette.TextPrimary, outline, 1, UiMetrics.BodyScale);

        long progress = view.Accepted ? view.Progress : 0L;
        string goal = _goal.Get(
            (quest.Id, quest.Kind, quest.Count, progress, version),
            static k => GameText.Get("quest." + k.Id + ".goal") + "  " + GameText.Format(
                "quest.progress",
                new TextArg("progress", k.Kind == QuestGoalKind.Talk ? 0 : (int)k.Progress),
                new TextArg("count", k.Kind == QuestGoalKind.Talk ? 1 : k.Count)));
        ColorRgba goalColor = view.Accepted && progress >= quest.Count ? UiPalette.ConfirmBorder : UiPalette.TextPrimary;
        spriteBatch.DrawOutlinedString(font, goal, new Vector2(x, card.Y + 148f), new TextLayoutOptions(maxWidth: width, wordWrap: true), goalColor, outline, 1, UiMetrics.BodyScale);

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("quest.reward"), new Vector2(x, card.Y + 200f), width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        // The item names come from the world's catalog, which arrives with the config.
        string reward = _reward.Get((world, quest, world.Items.Rules.ItemCatalog.Count, version), static k => RewardLine(k.World, k.Quest));
        spriteBatch.DrawOutlinedString(font, reward, new Vector2(x, card.Y + 220f), new TextLayoutOptions(maxWidth: width, wordWrap: true), UiPalette.TextWarm, outline, 1, UiMetrics.BodyScale);

        bool canSkip = CanSkip(world);
        RectangleF primary = QuestWindowLayout.Primary(in panel, canSkip);
        bool enabled = CanAccept(world) || CanTurnIn(world, npcNetworkId);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(view.Accepted ? "quest.turn_in" : "quest.accept"), in primary, enabled ? UiPalette.TextPrimary : UiPalette.TextDisabled, outline, UiMetrics.BodyScale);
        RectangleF track = QuestWindowLayout.Track(in panel, canSkip);
        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get(view.Tracked ? "quest.untrack" : "quest.track"), in track, track.Width - 8f, UiPalette.TextPrimary, outline, canSkip ? UiMetrics.CaptionScale : UiMetrics.BodyScale);
        if (canSkip)
        {
            RectangleF skip = QuestWindowLayout.Skip(in panel);
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get(askingToSkip ? "quest.skip_confirm" : "quest.skip"), in skip, skip.Width - 8f, UiPalette.TextPrimary, outline, UiMetrics.CaptionScale);
        }
    }

    private static int SpeakerOf(IWorldReadModel world, ulong npcNetworkId)
    {
        if (npcNetworkId == 0UL)
        {
            return 0;
        }

        // Indexed: enumerating the interface would allocate an enumerator on every frame.
        IReadOnlyList<RemoteEntityView> entities = world.RemoteEntities;
        for (int i = 0; i < entities.Count; i++)
        {
            RemoteEntityView entity = entities[i];
            if (entity.NetworkId == npcNetworkId)
            {
                return entity.ArchetypeId;
            }
        }

        return 0;
    }

    private static string RewardLine(IWorldReadModel world, QuestDefinition quest)
    {
        StringBuilder line = new();
        _ = line.Append(GameText.Format("quest.reward_gold", new TextArg("gold", quest.Gold)))
            .Append(", ")
            .Append(GameText.Format("quest.reward_xp", new TextArg("xp", quest.Xp)));
        foreach (QuestRewardItem item in quest.Items)
        {
            string name = world.Items.Rules.ItemCatalog.TryGetByCode(item.Item, out ItemCatalogEntry? entry)
                ? world.Items.GetDisplayName(entry.Id)
                : item.Item;
            _ = line.Append(", ").Append(GameText.Format("quest.reward_item", new TextArg("item", name), new TextArg("count", item.Count)));
        }

        return line.ToString();
    }
}
