// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Activities.Quests.Presentation;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Activities.Quests;

/// <summary>
/// The foot of a letter: the reward beside the one button, and one quiet line under them that follows, skips and says why
/// the button is off. A finished quest has only its reward and the word that it is done.
/// </summary>
internal sealed class QuestFooter
{
    private readonly IQuestSession _quests;
    private readonly IWorldTerrainView _terrain;

    internal QuestFooter(IQuestSession quests, IWorldTerrainView terrain, IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _quests = quests;
        _terrain = terrain;
        _reward = new QuestReward(inventory, cards);
    }

    private readonly QuestReward _reward;

    public void DrawSkin(in WindowFrame f, in QuestPage page, in RectangleF panel)
    {
        RectangleF line = QuestWindowLayout.RewardCells(in panel);
        _reward.Fill(page.Quest, in line);
        _reward.DrawSkin(in f, page.Quest, in line);
        if (!page.Current)
        {
            if (page.FinishedSince is null)
            {
                RectangleF done = QuestWindowLayout.Primary(in panel);
                UiPixelGlyphs.Draw(f.SpriteBatch, f.Skin, UiPixelGlyph.Tick, new Vector2(done.X + 7f, done.Y + (done.Height * 0.5f)), UiPalette.SuccessText);
            }

            if (page.CanReplay)
            {
                RectangleF replay = QuestWindowLayout.Replay(in panel);
                UiButton.Draw(f.SpriteBatch, f.Skin, in replay, UiButtonKind.Secondary, UiButton.Resolve(in replay, f.Mouse, page.PointerDown));
            }

            return;
        }

        bool enabled = QuestOffer.CanAccept(_quests) || QuestOffer.CanTurnIn(_terrain, _quests, page.NpcNetworkId);
        RectangleF main = QuestWindowLayout.Primary(in panel);
        UiButton.Draw(f.SpriteBatch, f.Skin, in main, UiButtonKind.Primary, UiButton.Resolve(in main, f.Mouse, page.PointerDown, enabled));
        RectangleF track = QuestWindowLayout.Track(in panel);
        UiCheckBox.Draw(f.SpriteBatch, f.Skin, in track, _quests.View.Tracked, f.Mouse is { } point && track.Contains(point));
        if (QuestOffer.CanSkip(_quests))
        {
            RectangleF skip = QuestWindowLayout.Skip(in panel);
            UiButton.Draw(
                f.SpriteBatch, f.Skin, in skip, page.AskingToSkip ? UiButtonKind.Danger : UiButtonKind.Secondary, UiButton.Resolve(in skip, f.Mouse, page.PointerDown));
        }
    }

    public void DrawGeometry(in WindowFrame f, in QuestPage page)
    {
        ThingSwell? swell = page.FinishedSince is { } since ? new ThingSwell(since, page.Style) : null;
        _reward.Cells.DrawGeometry(in f, swell);
    }

    public void DrawText(in WindowFrame f, in QuestPage page, in RectangleF panel)
    {
        RectangleF caption = QuestWindowLayout.RewardCaption(in panel);
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, GameText.Get("quest.reward"), new Vector2(caption.X, caption.Y), caption.Width, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        RectangleF line = QuestWindowLayout.RewardCells(in panel);
        _reward.DrawText(in f, page.Quest, in line);

        if (page.Current)
        {
            this.DrawActions(in f, in page, in panel);
        }
        else if (page.CanReplay)
        {
            RectangleF replay = QuestWindowLayout.Replay(in panel);
            UiButton.DrawLabel(
                f.SpriteBatch, f.Font, GameText.Get("quest.scene.replay"), in replay, UiButton.Resolve(in replay, f.Mouse, page.PointerDown),
                UiMetrics.CaptionScale);
        }

        if (!page.Current && page.FinishedSince is null)
        {
            RectangleF done = QuestWindowLayout.Primary(in panel);
            f.SpriteBatch.DrawOutlinedString(
                f.Font, GameText.Get("quest.done"), new Vector2(done.X + 20f, MathF.Floor(done.Y + ((done.Height - (f.Font.LineHeight * UiMetrics.BodyScale)) * 0.5f))),
                UiPalette.SuccessText, UiPalette.TextOutline, UiMetrics.BodyScale);
        }

        _reward.Cells.DrawText(in f);
    }

    public void DrawCard(in WindowFrame f)
    {
        if (!_reward.Cells.DrawCard(in f))
        {
            _reward.Cells.HideCard();
        }
    }

    private void DrawActions(in WindowFrame f, in QuestPage page, in RectangleF panel)
    {
        QuestView view = _quests.View;
        bool canSkip = QuestOffer.CanSkip(_quests);
        bool enabled = QuestOffer.CanAccept(_quests) || QuestOffer.CanTurnIn(_terrain, _quests, page.NpcNetworkId);
        RectangleF primary = QuestWindowLayout.Primary(in panel);
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get(view.Accepted ? "quest.turn_in" : "quest.accept"), in primary,
            UiButton.Resolve(in primary, f.Mouse, page.PointerDown, enabled));
        if (QuestOffer.BlockedKey(_terrain, _quests, page.NpcNetworkId) is { } blocked)
        {
            RectangleF reason = QuestWindowLayout.Reason(in panel, canSkip);
            float line = f.Font.LineHeight * UiMetrics.CaptionScale;
            UiText.DrawTruncatedOutlinedString(
                f.SpriteBatch, f.Font, GameText.Get(blocked), new Vector2(reason.X, MathF.Floor(reason.Center.Y - (line * 0.5f))), reason.Width,
                UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }

        RectangleF track = QuestWindowLayout.Track(in panel);
        UiCheckBox.DrawText(f.SpriteBatch, f.Font, GameText.Get("quest.track"), in track, view.Tracked);
        if (canSkip)
        {
            RectangleF skip = QuestWindowLayout.Skip(in panel);
            UiButton.DrawLabel(
                f.SpriteBatch, f.Font, GameText.Get(page.AskingToSkip ? "quest.skip_confirm" : "quest.skip"), in skip,
                UiButton.Resolve(in skip, f.Mouse, page.PointerDown), UiMetrics.CaptionScale);
        }
    }
}
