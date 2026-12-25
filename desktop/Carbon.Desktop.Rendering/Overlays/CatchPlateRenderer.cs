// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The small plate over a catch held up: the fish's name and its rarity's word, on the glass of the HUD with the rarity in
/// a bar down its left side (docs/art/look.md rule 9).
/// </summary>
internal sealed class CatchPlateRenderer
{
    private const float PadX = 8f;
    private const float PadY = 5f;
    private const float Gap = 6f;
    private const float Rise = 10f;
    private const float NameScale = 0.875f;
    private const float RarityScale = 0.75f;

    private uint _itemId;
    private string _name = string.Empty;
    private string _rarity = string.Empty;
    private ColorRgba _bar;
    private RectangleF _plate;
    private float _nameHeight;
    private float _alpha;

    /// <summary>Gets the plate on screen as last placed; empty when there is none.</summary>
    public RectangleF Plate => _plate;

    /// <summary>
    /// Places this frame's plate and returns the box of the world that it and the fish under it take, so that no name
    /// plate is laid over them; empty without a catch.
    /// </summary>
    public RectangleF Layout(CatchCard? card, IWorldReadModel world, CameraRig2D cameraRig, BitmapFont font, bool reduceMotion)
    {
        if (card is not { } shown)
        {
            _itemId = 0U;
            _plate = default;
            _alpha = 0f;
            return default;
        }

        if (shown.ItemId != _itemId)
        {
            this.Name(shown.ItemId, world);
        }

        Vector2 name = Size(font, _name, NameScale);
        Vector2 rarity = Size(font, _rarity, RarityScale);
        float width = MathF.Ceiling(MathF.Max(name.X, rarity.X)) + (PadX * 2f) + HudPlate.EdgeWidth;
        float height = MathF.Ceiling(name.Y + rarity.Y) + (PadY * 2f);
        Vector2 anchor = cameraRig.Camera.WorldToScreen(shown.Anchor);
        float rise = reduceMotion ? 0f : (1f - UiMotion.EaseOutBack(shown.Alpha)) * Rise;
        _plate = new RectangleF(MathF.Floor(anchor.X - (width * 0.5f)), MathF.Floor(anchor.Y - Gap - height + rise), width, height);
        _nameHeight = name.Y;
        _alpha = shown.Alpha;

        Vector2 topLeft = cameraRig.Camera.ScreenToWorld(new Vector2(_plate.X, _plate.Y));
        float right = cameraRig.Camera.ScreenToWorld(new Vector2(_plate.Right, _plate.Y)).X;
        float foot = shown.Anchor.Y + FishingCatchPainter.HeldSize;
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
        ColorRgba hairline = NameplateStyle.Fade(UiPalette.Hairline, _alpha);
        batch.FillRectangle(plate, NameplateStyle.Fade(UiPalette.PlateGlass, _alpha));
        batch.FillRectangle(new RectangleF(plate.X, plate.Y, plate.Width, 1f), hairline);
        batch.FillRectangle(new RectangleF(plate.X, plate.Bottom - 1f, plate.Width, 1f), hairline);
        batch.FillRectangle(new RectangleF(plate.Right - 1f, plate.Y + 1f, 1f, plate.Height - 2f), hairline);
        batch.FillRectangle(new RectangleF(plate.X, plate.Y, HudPlate.EdgeWidth, plate.Height), NameplateStyle.Fade(_bar, _alpha));
    }

    /// <summary>Draws the two words.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (_alpha <= 0f)
        {
            return;
        }

        float x = _plate.X + HudPlate.EdgeWidth + PadX;
        ColorRgba outline = NameplateStyle.Outline(_alpha);
        spriteBatch.DrawOutlinedString(font, _name, new Vector2(x, _plate.Y + PadY), NameplateStyle.Fade(UiPalette.TextPrimary, _alpha), outline, 1, NameScale);
        spriteBatch.DrawOutlinedString(
            font, _rarity, new Vector2(x, MathF.Floor(_plate.Y + PadY + _nameHeight)), NameplateStyle.Fade(_bar, _alpha), outline, 1, RarityScale);
    }

    private static Vector2 Size(BitmapFont font, string text, float scale)
    {
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default, scale);
        return new Vector2(size.Width, size.Height);
    }

    // Looked up once for a catch, not once a frame.
    private void Name(uint itemId, IWorldReadModel world)
    {
        _itemId = itemId;
        _name = world.Items.GetDisplayName(itemId);
        ItemRarity rarity = world.Items.Rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) ? entry.Rarity : ItemRarity.Common;
        _rarity = GameText.Get(rarity switch
        {
            ItemRarity.Uncommon => "tooltip.rarity.uncommon",
            ItemRarity.Rare => "tooltip.rarity.rare",
            ItemRarity.Epic => "tooltip.rarity.epic",
            ItemRarity.Legendary => "tooltip.rarity.legendary",
            ItemRarity.Common or _ => "tooltip.rarity.common",
        });
        _bar = rarity == ItemRarity.Common ? UiPalette.TextMuted : RarityPalette.Of(rarity);
    }
}
