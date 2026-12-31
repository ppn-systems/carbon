// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells.Cards;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;
using Carbon.Items.Rift;

namespace Carbon.Desktop.Hud.Activities.Rift;

/// <summary>
/// The first page of the rift window, at the Rift Keeper (ADR-189 D10): the tier, who goes, what is won, what waits, and
/// why the button is off before anyone presses it.
/// </summary>
internal sealed class RiftOpenPage
{
    private readonly IWorldInventoryView _inventory;

    internal RiftOpenPage(IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _inventory = inventory;
        _paid = new RewardCells(inventory, cards);
        _first = new RewardCells(inventory, cards);
    }

    private const int SignGrow = 3;
    private const float FirstGroupX = 108f;
    private const float CellsY = 28f;

    private readonly CachedLabel<(int Best, int Taken, int Version)> _limits = new();
    private readonly CachedLabel<(int Tier, int Level, int Version)> _tier = new();
    private readonly CachedLabel<(int Count, int Version)> _rooms = new();
    private readonly CachedLabel<(int Minutes, int Version)> _clock = new();
    private readonly RewardCells _paid;
    private readonly RewardCells _first;

    /// <summary>Gets who would go.</summary>
    public RiftCompany Company { get; } = new();

    /// <summary>Lays out the cells of what is won; call before the passes.</summary>
    public void Prepare(in RiftView view, in RectangleF panel, int tier)
    {
        RectangleF card = RiftWindowLayout.Prize(in panel);
        float y = card.Y + CellsY;
        _paid.Begin(new RectangleF(card.X + UiMetrics.CardInset, y, FirstGroupX - UiMetrics.CardInset, ItemCell.Small), ItemCellSize.Small);
        _first.Begin(new RectangleF(card.X + FirstGroupX, y, card.Width - FirstGroupX - UiMetrics.CardInset, ItemCell.Small), ItemCellSize.Small);
        if (!view.HasProgress)
        {
            return;
        }

        Add(_paid, _inventory, RiftRules.ShardItem, RiftRules.ShardsFor(tier));
        if (tier > view.BestTier)
        {
            Add(_first, _inventory, RiftRules.ShardItem, RiftRules.FirstClearShards);
            Add(_first, _inventory, RiftRules.ScrollItem, RiftRules.FirstClearScrolls(tier));
        }
    }

    /// <summary>Draws the cards, signs, stepper and button.</summary>
    public void DrawSkin(in HudWindowFrame f, in RiftView view, in RectangleF panel, int tier, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        NineSliceUiSkin skin = f.Skin;
        RectangleF stepper = RiftWindowLayout.Stepper(in panel);
        UiStepper.Draw(spriteBatch, skin, in stepper, tier, 1, view.MaxTier, hasMax: false, f.Mouse, pointerDown);

        RectangleF company = RiftWindowLayout.Company(in panel);
        RectangleF prize = RiftWindowLayout.Prize(in panel);
        RectangleF ahead = RiftWindowLayout.Ahead(in panel);
        DrawCard(spriteBatch, skin, in company);
        DrawCard(spriteBatch, skin, in prize);
        DrawCard(spriteBatch, skin, in ahead);
        if (this.Company.Count == 1)
        {
            // One alone stands in the middle of the card.
            UiPixelGlyphs.Draw(
                spriteBatch, skin, UiPixelGlyph.Person, new Vector2(company.Center.X, company.Y + 40f), UiPalette.TextWarm, 5);
        }

        for (int i = 0; this.Company.Count > 1 && i < this.Company.Count; i++)
        {
            RectangleF one = RiftWindowLayout.Companion(in panel, i, this.Company.Count);
            bool leads = this.Company.IsLeader(i);
            UiPixelGlyphs.Draw(
                spriteBatch, skin, leads ? UiPixelGlyph.Crown : UiPixelGlyph.Person, new Vector2(one.X + 7f, one.Center.Y),
                leads ? UiPalette.GoldText : UiPalette.TextPrimary, 2);
        }

        Sign(spriteBatch, skin, in panel, 0, RiftSign.Room, UiPalette.TextWarm);
        Sign(spriteBatch, skin, in panel, 1, RiftSign.Boss, UiPalette.EmberLight);
        Sign(spriteBatch, skin, in panel, 2, RiftSign.Clock, UiPalette.ManaText);
        _paid.DrawSkin(in f);
        _first.DrawSkin(in f);

        RectangleF open = RiftWindowLayout.Primary(in panel);
        UiButton.Draw(spriteBatch, skin, in open, UiButtonKind.Primary, UiButton.Resolve(in open, f.Mouse, pointerDown, this.Company.MayOpen));
    }

    /// <summary>Draws the icons of what is won.</summary>
    public void DrawGeometry(in HudWindowFrame f)
    {
        _paid.DrawGeometry(in f);
        _first.DrawGeometry(in f);
    }

    /// <summary>Draws the words.</summary>
    public void DrawText(in HudWindowFrame f, in RiftView view, in RectangleF panel, int tier, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        int version = GameText.Current.Version;
        float x = panel.X + UiMetrics.WindowInset;
        float width = panel.Width - (UiMetrics.WindowInset * 2f);
        string limits = _limits.Get(
            (view.BestTier, view.RewardsToday, version),
            static k => GameText.Format("rift.limits", new TextArg("tier", k.Best), new TextArg("taken", k.Taken)));
        Line(spriteBatch, font, limits, new Vector2(x, panel.Y + UiMetrics.WindowContentTop), width, UiPalette.TextPrimary, UiMetrics.BodyScale);
        Line(spriteBatch, font, GameText.Get("rift.how"), new Vector2(x, panel.Y + 68f), width, UiPalette.TextMuted, UiMetrics.CaptionScale);

        string label = _tier.Get(
            (tier, RiftRules.LevelOf(tier), version),
            static k => GameText.Format("rift.tier_level", new TextArg("tier", k.Tier), new TextArg("level", k.Level)));
        RectangleF stepper = RiftWindowLayout.Stepper(in panel);
        UiStepper.DrawText(spriteBatch, font, in stepper, label, default);

        this.DrawCompany(spriteBatch, font, in panel);
        this.DrawPrize(in f, in panel, view.BestTier, tier);
        this.DrawAhead(spriteBatch, font, in panel, version);

        RectangleF open = RiftWindowLayout.Primary(in panel);
        if (!this.Company.MayOpen)
        {
            RectangleF reason = RiftWindowLayout.Reason(in panel);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, font, GameText.Get("rift.error.not_leader"), in reason, reason.Width, UiPalette.TextWarm, UiPalette.TextOutline,
                UiMetrics.CaptionScale);
        }

        UiButton.DrawLabel(
            spriteBatch, font, GameText.Get("rift.open"), in open, UiButton.Resolve(in open, f.Mouse, pointerDown, this.Company.MayOpen));
    }

    /// <summary>Draws the card of the reward under the pointer and returns whether there is one.</summary>
    public bool DrawItemCard(in HudWindowFrame f)
    {
        bool paid = _paid.DrawCard(in f);
        if (!paid)
        {
            _paid.HideCard();
        }

        bool first = !paid && _first.DrawCard(in f);
        if (!first)
        {
            _first.HideCard();
        }

        return paid || first;
    }

    private void DrawCompany(SpriteBatch spriteBatch, BitmapFont font, in RectangleF panel)
    {
        RectangleF card = RiftWindowLayout.Company(in panel);
        Heading(spriteBatch, font, GameText.Get("rift.company.title"), in card);
        if (this.Company.IsAlone)
        {
            string alone = GameText.Get("rift.company.alone");
            float wide = font.MeasureString(alone).Width * UiMetrics.BodyScale;
            Line(
                spriteBatch, font, alone, new Vector2(MathF.Floor(card.Right - UiMetrics.CardInset - wide), card.Y + 6f), wide + 1f,
                UiPalette.TextWarm, UiMetrics.BodyScale);
        }

        if (this.Company.Count == 1)
        {
            RectangleF name = new(card.X, card.Y + 66f, card.Width, 22f);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, font, this.Company.Name(0), in name, card.Width - (UiMetrics.CardInset * 2f), UiPalette.TextPrimary,
                UiPalette.TextOutline, UiMetrics.BodyScale);
            return;
        }

        for (int i = 0; i < this.Company.Count; i++)
        {
            RectangleF one = RiftWindowLayout.Companion(in panel, i, this.Company.Count);
            Line(
                spriteBatch, font, this.Company.Name(i),
                new Vector2(one.X + 22f, MathF.Floor(one.Center.Y - (font.LineHeight * UiMetrics.BodyScale * 0.5f))), one.Width - 28f,
                UiPalette.TextPrimary, UiMetrics.BodyScale);
        }
    }

    private void DrawPrize(in HudWindowFrame f, in RectangleF panel, int best, int tier)
    {
        RectangleF card = RiftWindowLayout.Prize(in panel);
        Heading(f.SpriteBatch, f.Font, GameText.Get("rift.prize.title"), in card);
        _paid.DrawText(in f);
        _first.DrawText(in f);
        float y = card.Y + CellsY + ItemCell.Small + UiMetrics.Space1;
        Line(
            f.SpriteBatch, f.Font, GameText.Get("rift.prize.paid"), new Vector2(card.X + UiMetrics.CardInset, y), FirstGroupX - UiMetrics.Space4,
            UiPalette.TextMuted, UiMetrics.CaptionScale);
        if (tier > best)
        {
            Line(
                f.SpriteBatch, f.Font, GameText.Get("rift.prize.first"), new Vector2(card.X + FirstGroupX, y),
                card.Width - FirstGroupX - UiMetrics.CardInset, UiPalette.TextWarm, UiMetrics.CaptionScale);
        }
    }

    private void DrawAhead(SpriteBatch spriteBatch, BitmapFont font, in RectangleF panel, int version)
    {
        RectangleF card = RiftWindowLayout.Ahead(in panel);
        Heading(spriteBatch, font, GameText.Get("rift.ahead.title"), in card);
        string rooms = _rooms.Get(
            (RiftRules.MonsterRooms, version), static k => GameText.Format("rift.ahead.rooms", new TextArg("count", k.Count)));
        string clock = _clock.Get(
            (RiftRules.ClockMinutes, version), static k => GameText.Format("rift.ahead.clock", new TextArg("minutes", k.Minutes)));
        for (int i = 0; i < 3; i++)
        {
            RectangleF column = RiftWindowLayout.Waiting(in panel, i);
            RectangleF label = new(column.X, column.Bottom - 20f, column.Width, 18f);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, font, i == 0 ? rooms : i == 1 ? GameText.Get("rift.ahead.boss") : clock, in label, label.Width,
                UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
        }
    }

    private static void Add(RewardCells cells, IWorldInventoryView inventory, string code, int count)
    {
        // The names and art come from the world's catalog, which arrives with the config.
        if (inventory.Items.Rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? entry))
        {
            cells.Add(entry.Id, count);
        }
    }

    private static void DrawCard(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF card)
    {
        skin.DrawFill(spriteBatch, in card, UiPalette.GlassCard);
        skin.DrawOutline(spriteBatch, in card, UiPalette.Hairline);
    }

    private static void Sign(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF panel, int index, RiftSign sign, ColorRgba color)
    {
        RectangleF column = RiftWindowLayout.Waiting(in panel, index);
        RiftSigns.Draw(spriteBatch, skin, sign, new Vector2(column.Center.X, column.Y + 20f), color, SignGrow);
    }

    private static void Heading(SpriteBatch spriteBatch, BitmapFont font, string text, in RectangleF card) =>
        Line(
            spriteBatch, font, text, new Vector2(card.X + UiMetrics.CardInset, card.Y + 8f), card.Width * 0.5f, UiPalette.TextMuted,
            UiMetrics.CaptionScale);

    private static void Line(SpriteBatch spriteBatch, BitmapFont font, string text, Vector2 at, float width, ColorRgba color, float scale) =>
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, text, at, width, color, UiPalette.TextOutline, scale);
}
