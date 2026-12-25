// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.PlayerFrame;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Quests;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>
/// The letter of one quest: who speaks, the title and the words, the goal with its gauge, the reward, and for the current
/// quest the buttons. A finished quest can be read again but offers nothing.
/// </summary>
internal sealed class QuestLetter
{
    private readonly CachedLabel<(string Id, int Version)> _text = new();
    private readonly CachedLabel<(string Id, long Progress, int Count, int Version)> _count = new();
    private readonly CachedLabel<string> _titleKey = new();
    private readonly CachedLabel<string> _goalKey = new();
    private readonly QuestReward _reward = new();
    private readonly PortraitBust _bust = new();

    /// <summary>The words of a quest; the first quest's name the key that boards the balloon, the first night's the key that lies down.</summary>
    public static string BodyText(string questId) => GameText.Format(
        "quest." + questId + ".text",
        new TextArg("key", GameText.KeyName(GameAction.Interact)),
        new TextArg("rest", GameText.KeyName(GameAction.Rest)));

    public void DrawSkin(in HudWindowFrame f, QuestDefinition quest, bool current, ulong npcNetworkId, in RectangleF panel, bool pointerDown)
    {
        long progress = Progress(f.World, quest, current);
        RectangleF gauge = QuestWindowLayout.Gauge(in panel);
        int count = Needed(quest);
        UiGauge.Draw(f.SpriteBatch, f.Skin, in gauge, (float)progress / count, progress >= count ? UiPalette.SuccessText : UiPalette.Ember);
        RectangleF line = QuestWindowLayout.RewardCells(in panel);
        _reward.Fill(in f, quest, in line);
        _reward.DrawSkin(in f, quest, in line);
        if (SpeakerOf(f.World, npcNetworkId) != 0)
        {
            RectangleF portrait = QuestWindowLayout.Portrait(in panel);
            f.Skin.DrawFill(f.SpriteBatch, in portrait, UiPalette.GlassCell);
        }

        if (!current)
        {
            RectangleF primary = QuestWindowLayout.Primary(in panel);
            UiPixelGlyphs.Draw(f.SpriteBatch, f.Skin, UiPixelGlyph.Tick, new Vector2(primary.X + 7f, primary.Y + (primary.Height * 0.5f)), UiPalette.SuccessText);
            return;
        }

        bool enabled = QuestOffer.CanAccept(f.World) || QuestOffer.CanTurnIn(f.World, npcNetworkId);
        RectangleF main = QuestWindowLayout.Primary(in panel);
        UiButton.Draw(f.SpriteBatch, f.Skin, in main, UiButtonKind.Primary, UiButton.Resolve(in main, f.Mouse, pointerDown, enabled));
        RectangleF track = QuestWindowLayout.Track(in panel);
        UiCheckBox.Draw(f.SpriteBatch, f.Skin, in track, f.World.Quests.View.Tracked, f.Mouse is { } point && track.Contains(point));
        if (QuestOffer.CanSkip(f.World))
        {
            RectangleF skip = QuestWindowLayout.Skip(in panel);
            UiButton.Draw(f.SpriteBatch, f.Skin, in skip, UiButtonKind.Secondary, UiButton.Resolve(in skip, f.Mouse, pointerDown));
        }
    }

    public void DrawGeometry(in HudWindowFrame f, ulong npcNetworkId, in RectangleF panel)
    {
        _reward.Cells.DrawGeometry(in f);
        int speaker = SpeakerOf(f.World, npcNetworkId);
        if (speaker == 0 || f.Art is not { } art || !art.TryGetNpc((ushort)speaker, out CompiledVectorRig? rig))
        {
            return;
        }

        RectangleF portrait = QuestWindowLayout.Portrait(in panel);
        VectorRigRenderer.DrawPortraitRig(
            f.Geometry, _bust.Of(rig), portrait.Center + new Vector2(0f, 2f), QuestWindowLayout.PortraitSide, Direction8.South, "idle", f.AnimTime, art: art);
    }

    public void DrawText(in HudWindowFrame f, QuestDefinition quest, bool current, ulong npcNetworkId, in RectangleF panel, bool pointerDown, bool askingToSkip)
    {
        BitmapFont font = f.Font;
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        RectangleF words = QuestWindowLayout.Words(in panel, SpeakerOf(f.World, npcNetworkId) != 0);
        string title = GameText.Get(_titleKey.Get(quest.Id, static id => "quest." + id + ".title"));
        NineSliceUiSkin.DrawTruncatedOutlinedString(f.SpriteBatch, font, title, new Vector2(words.X, words.Y), words.Width, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
        string text = _text.Get((quest.Id, version), static k => BodyText(k.Id));
        float top = words.Y + MathF.Round(font.LineHeight * UiMetrics.TitleScale) + UiMetrics.Space2;
        f.SpriteBatch.DrawOutlinedString(
            font, text, new Vector2(words.X, top), new TextLayoutOptions(maxWidth: words.Width, wordWrap: true), UiPalette.TextPrimary, outline, 1, UiMetrics.BodyScale);

        this.DrawGoal(in f, quest, current, in panel);
        RectangleF caption = QuestWindowLayout.RewardCaption(in panel);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            f.SpriteBatch, font, GameText.Get("quest.reward"), new Vector2(caption.X, caption.Y), caption.Width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        RectangleF line = QuestWindowLayout.RewardCells(in panel);
        _reward.DrawText(in f, quest, in line);

        if (!current)
        {
            RectangleF done = QuestWindowLayout.Primary(in panel);
            f.SpriteBatch.DrawOutlinedString(
                font, GameText.Get("quest.done"), new Vector2(done.X + 20f, MathF.Floor(done.Y + ((done.Height - (font.LineHeight * UiMetrics.BodyScale)) * 0.5f))),
                UiPalette.SuccessText, outline, 1, UiMetrics.BodyScale);
        }
        else
        {
            this.DrawActions(in f, npcNetworkId, in panel, pointerDown, askingToSkip);
        }

        _reward.Cells.DrawText(in f);
    }

    public void DrawCard(in HudWindowFrame f)
    {
        if (!_reward.Cells.DrawCard(in f))
        {
            _reward.Cells.HideCard();
        }
    }

    /// <summary>The archetype of the character the player talks to, or 0 when the book was opened with its key.</summary>
    public static int SpeakerOf(IWorldReadModel world, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(world);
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

    private static int Needed(QuestDefinition quest) => quest.Kind == QuestGoalKind.Talk ? 1 : quest.Count;

    // A finished quest is full; a talk quest counts only when it is handed in.
    private static long Progress(IWorldReadModel world, QuestDefinition quest, bool current) =>
        !current ? Needed(quest)
        : quest.Kind == QuestGoalKind.Talk || !world.Quests.View.Accepted ? 0L
        : Math.Min(world.Quests.View.Progress, quest.Count);

    private void DrawGoal(in HudWindowFrame f, QuestDefinition quest, bool current, in RectangleF panel)
    {
        long progress = Progress(f.World, quest, current);
        string count = _count.Get(
            (quest.Id, progress, Needed(quest), GameText.Current.Version),
            static k => GameText.Format("quest.progress", new TextArg("progress", k.Progress.ToString(CultureInfo.InvariantCulture)), new TextArg("count", k.Count)));
        RectangleF goal = QuestWindowLayout.Goal(in panel);
        float width = f.Font.MeasureString(count, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        ColorRgba color = progress >= Needed(quest) ? UiPalette.SuccessText : UiPalette.TextPrimary;
        f.SpriteBatch.DrawOutlinedString(f.Font, count, new Vector2(goal.Right - width, goal.Y), color, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, GameText.Get(_goalKey.Get(quest.Id, static id => "quest." + id + ".goal")), new Vector2(goal.X, goal.Y), goal.Width - width - UiMetrics.Space2,
            color, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private void DrawActions(in HudWindowFrame f, ulong npcNetworkId, in RectangleF panel, bool pointerDown, bool askingToSkip)
    {
        QuestView view = f.World.Quests.View;
        bool canSkip = QuestOffer.CanSkip(f.World);
        bool enabled = QuestOffer.CanAccept(f.World) || QuestOffer.CanTurnIn(f.World, npcNetworkId);
        RectangleF primary = QuestWindowLayout.Primary(in panel);
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get(view.Accepted ? "quest.turn_in" : "quest.accept"), in primary,
            UiButton.Resolve(in primary, f.Mouse, pointerDown, enabled));
        if (QuestOffer.BlockedKey(f.World, npcNetworkId) is { } blocked)
        {
            RectangleF reason = QuestWindowLayout.Reason(in panel, canSkip);
            string text = GameText.Get(blocked);
            float line = f.Font.LineHeight * UiMetrics.CaptionScale;
            bool fits = f.Font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width <= reason.Width;
            RectangleF box = fits ? new RectangleF(reason.X, MathF.Floor(reason.Center.Y - (line * 0.5f)), reason.Width, line * 2f) : reason;
            _ = TwoLineText.Draw(f.SpriteBatch, f.Font, text, in box, UiPalette.TextMuted);
        }

        RectangleF track = QuestWindowLayout.Track(in panel);
        UiCheckBox.DrawText(f.SpriteBatch, f.Font, GameText.Get("quest.track"), in track, view.Tracked);
        if (canSkip)
        {
            RectangleF skip = QuestWindowLayout.Skip(in panel);
            UiButton.DrawLabel(
                f.SpriteBatch, f.Font, GameText.Get(askingToSkip ? "quest.skip_confirm" : "quest.skip"), in skip,
                UiButton.Resolve(in skip, f.Mouse, pointerDown), UiMetrics.CaptionScale);
        }
    }
}
