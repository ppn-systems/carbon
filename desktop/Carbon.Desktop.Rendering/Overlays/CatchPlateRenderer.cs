// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Fishing.Painters;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The small plate over a catch held up, on the glass of the HUD with the rarity in a bar down its left side
/// (docs/art/look.md rule 9): the fish's name and weight, under them its size (rubbish: its rarity's word). A perfect
/// contest and a new record are said in gold, with a gold line on top and a small glint at both ends of it.
/// </summary>
internal sealed class CatchPlateRenderer
{
    private const float PadX = 8f;
    private const float PadY = 5f;
    private const float Gap = 6f;
    private const float Rise = 10f;
    private const float NameScale = 0.875f;
    private const float RarityScale = 0.75f;
    private const float WeightGap = 7f;

    private (uint ItemId, bool Perfect, uint Grams, FishSize Size, bool Record) _said;
    private string _name = string.Empty;
    private string _weight = string.Empty;
    private string _rarity = string.Empty;
    private string _gold = string.Empty;
    private float _nameWidth;
    private float _rarityWidth;
    private ColorRgba _bar;
    private RectangleF _plate;
    private float _nameHeight;
    private float _alpha;
    private OverlayScale _scale = OverlayScale.One;

    /// <summary>
    /// Places this frame's plate and returns the box of the world no name plate may be laid over: the plate and the fish
    /// under it when there is a catch, else nothing.
    /// </summary>
    public RectangleF Layout(
        CatchCard? card, IWorldInventoryView inventory, CameraRig2D cameraRig, BitmapFont font, OverlayScale scale, bool reduceMotion)
    {
        if (card is not { } shown)
        {
            _said = default;
            _plate = default;
            _alpha = 0f;
            return default;
        }

        if ((shown.ItemId, shown.IsPerfect, shown.Grams, shown.Size, shown.IsRecord) != _said)
        {
            this.Name(in shown, inventory);
        }

        Vector2 name = Size(font, _name, NameScale);
        Vector2 weight = Size(font, _weight, RarityScale);
        float first = _weight.Length == 0 ? name.X : name.X + WeightGap + weight.X;
        Vector2 rarity = Size(font, _rarity, RarityScale);
        Vector2 gold = Size(font, _gold, RarityScale);
        float width = scale.Span(MathF.Max(first, rarity.X + gold.X)) + (scale.Round(PadX) * 2f) + scale.Line(HudPlate.EdgeWidth);
        float height = scale.Span(name.Y + rarity.Y) + (scale.Round(PadY) * 2f);
        Vector2 anchor = cameraRig.Camera.WorldToScreen(shown.Anchor);
        float rise = reduceMotion ? 0f : (1f - UiMotion.EaseOutBack(shown.Alpha)) * Rise * scale.Pixels;
        _plate = new RectangleF(MathF.Floor(anchor.X - (width * 0.5f)), MathF.Floor(anchor.Y - scale.Round(Gap) - height + rise), width, height);
        _scale = scale;
        _nameWidth = scale.Span(name.X + WeightGap);
        _rarityWidth = scale.Span(rarity.X);
        _nameHeight = scale.Span(name.Y);
        _alpha = shown.Alpha;

        Vector2 topLeft = cameraRig.Camera.ScreenToWorld(new Vector2(_plate.X, _plate.Y));
        float right = cameraRig.Camera.ScreenToWorld(new Vector2(_plate.Right, _plate.Y)).X;
        float foot = shown.Anchor.Y + FishingCatchPainter.HeldAcross(shown.Size);
        return new RectangleF(topLeft.X, topLeft.Y, right - topLeft.X, foot - topLeft.Y);
    }

    /// <summary>Draws the glass, the hairline and the bar.</summary>
    public void DrawGeometry(GeometryBatch batch)
    {
        if (_alpha <= 0f)
        {
            return;
        }

        RectangleF plate = _plate;
        float line = _scale.Line(1f);
        ColorRgba hairline = NameplateStyle.Fade(UiPalette.Hairline, _alpha);
        batch.FillRectangle(plate, NameplateStyle.Fade(UiPalette.PlateGlass, _alpha));
        batch.FillRectangle(new RectangleF(plate.X, plate.Y, plate.Width, line), hairline);
        batch.FillRectangle(new RectangleF(plate.X, plate.Bottom - line, plate.Width, line), hairline);
        batch.FillRectangle(new RectangleF(plate.Right - line, plate.Y + line, line, plate.Height - (line * 2f)), hairline);
        batch.FillRectangle(new RectangleF(plate.X, plate.Y, _scale.Line(HudPlate.EdgeWidth), plate.Height), NameplateStyle.Fade(_bar, _alpha));
        if (_gold.Length > 0)
        {
            ColorRgba gold = NameplateStyle.Fade(UiPalette.GoldText, _alpha);
            batch.FillRectangle(new RectangleF(plate.X, plate.Y - line, plate.Width, line), gold);
            this.Glint(batch, new Vector2(plate.X, plate.Y), gold);
            this.Glint(batch, new Vector2(plate.Right, plate.Y), gold);
        }
    }

    /// <summary>Draws the words.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (_alpha <= 0f)
        {
            return;
        }

        float x = _plate.X + _scale.Line(HudPlate.EdgeWidth) + _scale.Round(PadX);
        float y = _plate.Y + _scale.Round(PadY);
        ColorRgba outline = NameplateStyle.Fade(UiPalette.TextOutline, _alpha);
        spriteBatch.DrawOutlinedString(font, _name, _scale.Units(x, y), NameplateStyle.Fade(UiPalette.TextPrimary, _alpha), outline, NameScale);
        if (_weight.Length > 0)
        {
            spriteBatch.DrawOutlinedString(
                font, _weight, _scale.Units(x + _nameWidth, y + _scale.Round(1f)), NameplateStyle.Fade(UiPalette.TextPrimary, _alpha), outline, RarityScale);
        }

        spriteBatch.DrawOutlinedString(font, _rarity, _scale.Units(x, y + _nameHeight), NameplateStyle.Fade(_bar, _alpha), outline, RarityScale);
        if (_gold.Length > 0)
        {
            spriteBatch.DrawOutlinedString(
                font, _gold, _scale.Units(x + _rarityWidth, y + _nameHeight), NameplateStyle.Fade(UiPalette.GoldText, _alpha), outline, RarityScale);
        }
    }

    // A four-pointed glint of square cells.
    private void Glint(GeometryBatch batch, Vector2 at, ColorRgba color)
    {
        float cell = _scale.Line(2f);
        float half = MathF.Floor(cell * 0.5f);
        batch.FillRectangle(new RectangleF(at.X - half - (cell * 2f), at.Y - half, cell * 5f, cell), color);
        batch.FillRectangle(new RectangleF(at.X - half, at.Y - half - (cell * 2f), cell, cell * 5f), color);
        batch.FillRectangle(new RectangleF(at.X - half, at.Y - half, cell, cell), NameplateStyle.Fade(ColorRgba.White, _alpha));
    }

    private static Vector2 Size(BitmapFont font, string text, float scale)
    {
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default, scale);
        return new Vector2(size.Width, size.Height);
    }

    // Looked up once for a catch, not once a frame.
    private void Name(in CatchCard card, IWorldInventoryView inventory)
    {
        _said = (card.ItemId, card.IsPerfect, card.Grams, card.Size, card.IsRecord);
        _name = inventory.Items.GetDisplayName(card.ItemId);
        _weight = card.Grams > 0U ? FishWords.Weight(card.Grams) : string.Empty;
        ItemRarity rarity = ItemRarities.Of(inventory.Items.Rules, card.ItemId);
        string kind = card.Size == FishSize.None ? ItemRarities.NameOf(rarity) : FishWords.Size(card.Size);
        _gold = (card.IsPerfect, card.IsRecord) switch
        {
            (true, true) => $"{GameText.Get("fishing.perfect")} · {GameText.Get("fishing.new_record")}",
            (true, false) => GameText.Get("fishing.perfect"),
            (false, true) => GameText.Get("fishing.new_record"),
            (false, false) => string.Empty,
        };
        _rarity = _gold.Length > 0 ? $"{kind} · " : kind;
        _bar = rarity == ItemRarity.Common ? UiPalette.TextMuted : RarityPalette.Of(rarity);
    }
}
