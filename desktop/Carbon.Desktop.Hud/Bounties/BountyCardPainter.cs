// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>Draws one contract card: the rank, the task, its gauge, the reward and the button. One painter per card.</summary>
internal sealed class BountyCardPainter
{
    private const float BarWidth = 3f;
    private const float Glyph = 14f;

    private readonly CachedText _objective = new();
    private readonly CachedText _gold = new();
    private readonly CachedLabel<(int Version, int Gold)> _singleGold = new();
    private readonly CachedText _diamonds = new();
    private readonly CachedText _tickets = new();
    private readonly CachedText _label = new();
    private ObjectiveKey _key;
    private string _body = string.Empty;

    private readonly record struct ObjectiveKey(
        int LangVersion, int ItemCount, int MonsterCount, BountyObjectiveKind Kind, BountySlotState State, ushort TargetId, ushort Current, ushort Required);

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF card, in BountyContractView c, BountyBoardButton button, Vector2? mouse, bool pointerDown)
    {
        UiSurface.DrawCard(spriteBatch, skin, in card);
        ColorRgba stripe = c.IsReadyToClaim ? UiPalette.SuccessText : button.Dimmed ? UiPalette.BorderSubtle : BountyTierPalette.For(c.Tier).Accent;
        skin.DrawFill(spriteBatch, new RectangleF(card.X, card.Y, BarWidth, card.Height), stripe);
        if (c.State is BountySlotState.Accepted or BountySlotState.Completed)
        {
            RectangleF bar = BountyBoardLayout.ProgressBarRect(card);
            UiGauge.Draw(
                spriteBatch, skin, in bar, c.RequiredCount > 0 ? Math.Clamp((float)c.CurrentCount / c.RequiredCount, 0f, 1f) : 0f,
                c.IsReadyToClaim ? UiPalette.SuccessText : BountyTierPalette.For(c.Tier).Accent);
        }

        RectangleF action = BountyBoardLayout.ActionRect(card);
        UiButton.Draw(spriteBatch, skin, in action, button.Kind, UiButton.Resolve(in action, mouse, pointerDown, button.Enabled));
        RectangleF reward = BountyBoardLayout.GoldFrameRect(card);
        float middle = reward.Y + (reward.Height * 0.5f);
        MoneyText.DrawSign(spriteBatch, skin, new Vector2(reward.X, middle), diamond: false, !button.Dimmed);
        MoneyText.DrawSign(spriteBatch, skin, new Vector2(reward.X + DiamondAt, middle), diamond: true, !button.Dimmed);
    }

    public static void DrawGeometry(GeometryBatch batch, in RectangleF card, bool dimmed)
    {
        RectangleF reward = BountyBoardLayout.GoldFrameRect(card);
        BountyTierPalette.DrawTicketIcon(batch, new Vector2(reward.X + TicketAt + 6f, reward.Y + (reward.Height * 0.5f)), dimmed);
    }

    private static float DiamondAt => 120f;

    private static float TicketAt => 200f;

    /// <summary>Draws the card's words and returns the task when it was cut, so that a tip can show it whole.</summary>
    public string? DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, in RectangleF card, in BountyContractView c, BountyBoardButton button, Vector2? mouse, bool pointerDown)
    {
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF rank = BountyBoardLayout.RankRect(card);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, BountyTextFormatter.GetTierName(c.Tier), new Vector2(rank.X, rank.Y), rank.Width * 0.6f,
            button.Dimmed ? UiPalette.TextMuted : BountyTierPalette.For(c.Tier).Accent, outline, UiMetrics.CaptionScale);
        if (c.State is BountySlotState.Completed or BountySlotState.Accepted)
        {
            string status = GameText.Get(c.State == BountySlotState.Completed ? "bounty.status.ready" : "bounty.status.active");
            float width = font.MeasureString(status, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            spriteBatch.DrawOutlinedString(
                font, status, new Vector2(rank.Right - width, rank.Y), c.IsReadyToClaim ? UiPalette.SuccessText : UiPalette.TextWarm, outline, 1, UiMetrics.CaptionScale);
        }

        RectangleF text = BountyBoardLayout.TextRect(card);
        (string body, ColorRgba color) = this.Body(world, in c, button);
        bool cut = TwoLineText.Draw(spriteBatch, font, body, in text, color, scale: UiMetrics.BodyScale);
        this.DrawReward(spriteBatch, font, in card, in c, button.Dimmed);
        RectangleF action = BountyBoardLayout.ActionRect(card);
        UiButton.DrawLabel(spriteBatch, font, _label.Format(button.LabelKey), in action, UiButton.Resolve(in action, mouse, pointerDown, button.Enabled), UiMetrics.CaptionScale);
        return cut && mouse is { } point && text.Contains(point) ? body : null;
    }

    private (string Body, ColorRgba Color) Body(IWorldReadModel world, in BountyContractView c, BountyBoardButton button)
    {
        if (c.State == BountySlotState.Available)
        {
            return (GameText.Get(button.Dimmed ? "bounty.exhausted_desc" : "bounty.sealed_desc"), UiPalette.TextMuted);
        }

        ObjectiveKey key = new(
            GameText.Current.Version, world.Items.Rules.ItemCatalog.Count, world.MonsterIds.Count, c.ObjectiveKind, c.State, c.TargetId, c.CurrentCount, c.RequiredCount);
        if (_key != key)
        {
            _key = key;
            _body = BountyTextFormatter.FormatObjective(_objective, world, in c);
        }

        return (_body, c.IsReadyToClaim ? UiPalette.SuccessText : button.Dimmed ? UiPalette.TextMuted : UiPalette.TextPrimary);
    }

    private void DrawReward(SpriteBatch spriteBatch, BitmapFont font, in RectangleF card, in BountyContractView c, bool dimmed)
    {
        RectangleF reward = BountyBoardLayout.GoldFrameRect(card);
        (int min, int max) = BountyBoardModalWidget.GoldRange(in c);
        BountyTierSpec spec = c.TierSpec;
        string gold = min == max
            ? _singleGold.Get((GameText.Current.Version, max), static k => GameText.Numbers.Compact((ulong)k.Gold))
            : _gold.Format(
                "bounty.reward_range",
                TextArg.Compact("min", (ulong)min),
                TextArg.Compact("max", (ulong)max));
        string diamonds = _diamonds.Format("bounty.reward_range", new TextArg("min", spec.MinDiamonds), new TextArg("max", spec.MaxDiamonds));
        string tickets = _tickets.Format("bounty.reward_ticket", new TextArg("count", spec.MaxTickets));
        float y = MathF.Floor(reward.Y + ((reward.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f));
        ColorRgba outline = UiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, gold, new Vector2(reward.X + Glyph, y), MoneyText.Color(diamond: false, !dimmed), outline, 1, UiMetrics.CaptionScale);
        spriteBatch.DrawOutlinedString(font, diamonds, new Vector2(reward.X + DiamondAt + Glyph, y), MoneyText.Color(diamond: true, !dimmed), outline, 1, UiMetrics.CaptionScale);
        spriteBatch.DrawOutlinedString(font, tickets, new Vector2(reward.X + TicketAt + Glyph + 2f, y), dimmed ? UiPalette.TextMuted : UiPalette.TextWarm, outline, 1, UiMetrics.CaptionScale);
    }
}
