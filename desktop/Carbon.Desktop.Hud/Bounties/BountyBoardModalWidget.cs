// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Landmarks;
using Carbon.Desktop.Hud.Villages;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// The daily bounty board (ADR-077): the day's counters and rule, then eight contract cards in two columns. Targets stay
/// sealed until a contract is accepted.
/// </summary>
internal sealed class BountyBoardModalWidget
{
    private readonly CachedText _header = new();
    private readonly CachedText _turnsLeft = new();
    private readonly CachedText _activeLimit = new();
    private readonly CachedText _exhaustedRule = new();
    private readonly BountyDayText _day = new();
    private readonly BountyCardPainter[] _cards = CreateCards();

    /// <summary>The gold a card shows: the range of its rank, both ends held to the most the server says it pays.</summary>
    internal static (int Min, int Max) GoldRange(in BountyContractView c) =>
        (Math.Min(c.TierSpec.MinGold, c.RewardGold), Math.Min(c.TierSpec.MaxGold, c.RewardGold));

    /// <summary>Draws the board without its scrim, which the window draws.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown = false,
        (int TileX, int TileY)? boardTile = null)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(world);

        (float ox, float oy) = BountyBoardLayout.Origin(viewportWidth, viewportHeight);
        BountyBoardView board = world.Bounties.Board;
        IReadOnlyList<BountyContractView> contracts = board.Contracts;
        int count = Math.Min(contracts.Count, BountyBoardLayout.MaxSlots);
        bool hasActive = board.HasActiveContract;
        bool noTurns = board.RemainingDailyTurns <= 0;

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        RectangleF panel = BountyBoardLayout.PanelRect(ox, oy);
        RectangleF close = BountyBoardLayout.CloseRect(ox, oy);
        UiWindowFrame.Draw(spriteBatch, skin, in panel, UiButton.Resolve(in close, mouse, pointerDown));
        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            BountyCardPainter.DrawSkin(spriteBatch, skin, in card, in c, Button(board, in c, hasActive, noTurns), mouse, pointerDown);
        }

        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            BountyCardPainter.DrawGeometry(geometryBatch, BountyBoardLayout.CardRect(ox, oy, i), Button(board, in c, hasActive, noTurns).Dimmed);
        }

        UiWindowFrame.DrawCloseGlyph(geometryBatch, in panel);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawHeader(spriteBatch, font, world, board, ox, oy);
        DrawVillage(spriteBatch, font, world, boardTile, ox, oy);
        string? tip = null;
        RectangleF anchor = default;
        for (int i = 0; i < count; i++)
        {
            BountyContractView c = contracts[i];
            RectangleF card = BountyBoardLayout.CardRect(ox, oy, i);
            if (_cards[i].DrawText(spriteBatch, font, world, in card, in c, Button(board, in c, hasActive, noTurns), mouse, pointerDown) is { } cut)
            {
                tip = cut;
                anchor = BountyBoardLayout.TextRect(card);
            }
        }

        if (tip is not null)
        {
            TextTip.Draw(spriteBatch, skin, font, tip, in anchor, viewportWidth, viewportHeight);
        }

        spriteBatch.End();
    }

    private static BountyBoardButton Button(BountyBoardView board, in BountyContractView c, bool hasActive, bool noTurns) =>
        BountyBoardButton.For(in c, hasActive, noTurns, board.PendingAbandonSlot == c.SlotIndex);

    private void DrawHeader(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, BountyBoardView board, float ox, float oy)
    {
        ColorRgba outline = UiPalette.TextOutline;
        bool hasActive = board.HasActiveContract;
        bool noTurns = board.RemainingDailyTurns <= 0;
        RectangleF counters = BountyBoardLayout.CountersRect(ox, oy);
        string turns = _turnsLeft.Format("bounty.turns_left", new TextArg("left", board.RemainingDailyTurns), new TextArg("max", board.EffectiveMaxTurns));
        string active = _activeLimit.Format("bounty.active_limit", new TextArg("count", hasActive ? 1 : 0));
        float activeWidth = font.MeasureString(active, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        float turnsWidth = font.MeasureString(turns, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        float y = MathF.Floor(counters.Y + ((counters.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f));
        spriteBatch.DrawOutlinedString(font, active, new Vector2(counters.Right - activeWidth, y), hasActive ? UiPalette.TextWarm : UiPalette.TextMuted, outline, 1, UiMetrics.CaptionScale);
        spriteBatch.DrawOutlinedString(
            font, turns, new Vector2(counters.Right - activeWidth - UiMetrics.Space4 - turnsWidth, y), noTurns ? UiPalette.DangerText : UiPalette.TextWarm, outline, 1, UiMetrics.CaptionScale);

        string title = _header.Format("bounty.title", TextArg.Ungrouped("day", board.DayNumber));
        float left = ox + UiMetrics.WindowInset;
        UiWindowFrame.DrawTitle(spriteBatch, font, title, left, oy, counters.Right - activeWidth - turnsWidth - UiMetrics.Space4 - UiMetrics.Space2 - left);

        bool asking = board.PendingAbandonSlot is not null;
        bool ready = board.HasReadyToClaim;
        string rule = asking ? GameText.Get("bounty.rule_abandon")
            : ready ? GameText.Get("bounty.rule_ready")
            : hasActive ? GameText.Get("bounty.rule_busy")
            : noTurns ? _exhaustedRule.Format("bounty.rule_exhausted", new TextArg("max", board.EffectiveMaxTurns))
            : GameText.Get("bounty.rule_idle");
        ColorRgba color = asking || (noTurns && !hasActive) ? UiPalette.DangerText : ready ? UiPalette.SuccessText : hasActive ? UiPalette.TextWarm : UiPalette.TextMuted;
        RectangleF banner = BountyBoardLayout.BannerRect(ox, oy);
        UiText.DrawCenteredTruncatedText(spriteBatch, font, rule, in banner, banner.Width, color, outline, UiMetrics.BodyScale);

        // A refusal takes the footer until the next answer, as the tower's window does.
        string? footerText = board.Refusal != BountyRefusal.None
            ? BountyTextFormatter.RefusalText(board.Refusal)
            : _day.For(hasActive, world.Bounties.ClockHour);
        if (footerText is not null)
        {
            RectangleF footer = BountyBoardLayout.FooterRect(ox, oy);
            ColorRgba footerColor = board.Refusal != BountyRefusal.None ? UiPalette.TextWarm : UiPalette.TextMuted;
            UiText.DrawCenteredText(spriteBatch, font, footerText, in footer, footerColor, outline, UiMetrics.CaptionScale);
        }
    }

    // At the left of the rule line, the village the board stands in.
    private static void DrawVillage(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, (int TileX, int TileY)? boardTile, float ox, float oy)
    {
        if (boardTile is { } tile && VillageLookup.TryGetAt(world, tile.TileX, tile.TileY, out PointOfInterest village))
        {
            string name = VillageNames.Of(world.WorldSeed, village.Type, village.TileX, village.TileY);
            spriteBatch.DrawOutlinedString(
                font, name, new Vector2(BountyBoardLayout.BannerRect(ox, oy).X, BountyBoardLayout.BannerRect(ox, oy).Y + UiMetrics.Space1), UiPalette.TextWarm, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
        }
    }

    private static BountyCardPainter[] CreateCards()
    {
        BountyCardPainter[] cards = new BountyCardPainter[BountyBoardLayout.MaxSlots];
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i] = new BountyCardPainter();
        }

        return cards;
    }
}
