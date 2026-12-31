// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The bait sign beside one's own float while a fish is awaited or on the hook (ADR-209 D8): the bait's icon and how many
/// are left in the bag, on a slip of the HUD's glass.
/// </summary>
internal sealed class BaitSignRenderer
{
    private const float Pad = 3f;
    private const float Icon = 16f;
    private const float Gap = 2f;
    private const float TextScale = 0.75f;

    // How far right of the float's point and above it the sign stands.
    private const float Beside = 12f;
    private const float Above = 14f;

    private int _count = -1;
    private string _text = string.Empty;
    private uint _baitId;
    private RectangleF _sign;
    private Vector2 _textAt;
    private OverlayScale _scale = OverlayScale.One;

    /// <summary>Gets the sign on screen this frame; empty when none shows.</summary>
    public RectangleF Sign => _sign;

    /// <summary>Places this frame's sign.</summary>
    public void Layout(IWorldTerrainView terrain, IWorldInventoryView inventory, CameraRig2D cameraRig, BitmapFont font, OverlayScale scale)
    {
        FishingView line = terrain.Fishing.View;
        _sign = default;
        if (line.BaitId == 0U || line.Phase is not (FishingPhase.Waiting or FishingPhase.Bite))
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        int count = PlayerInventoryLayout.CountItem(slots, line.BaitId);
        if (count != _count)
        {
            _count = count;
            _text = "×" + GameText.Numbers.Quantity(count);
        }

        _baitId = line.BaitId;
        _scale = scale;
        TextMeasureOutcome text = font.MeasureString(_text, TextLayoutOptions.Default, TextScale);
        float pad = scale.Round(Pad);
        float icon = scale.Round(Icon);
        float width = (pad * 2f) + icon + scale.Round(Gap) + scale.Span(text.Width);
        float height = (pad * 2f) + icon;
        Vector2 water = cameraRig.Camera.WorldToScreen(CastDirector.WaterOf(line.TileX, line.TileY, terrain.ChunkWorld.TileSize));
        _sign = new RectangleF(MathF.Floor(water.X + scale.Round(Beside)), MathF.Floor(water.Y - scale.Round(Above) - height), width, height);
        _textAt = new Vector2(_sign.X + pad + icon + scale.Round(Gap), _sign.Y + MathF.Floor((height - scale.Span(text.Height)) * 0.5f));
    }

    /// <summary>Draws the glass, its hairline and the bait's icon.</summary>
    public void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art)
    {
        if (_sign.Width <= 0f)
        {
            return;
        }

        float line = _scale.Line(1f);
        batch.FillRectangle(_sign, UiPalette.PlateGlass);
        batch.FillRectangle(new RectangleF(_sign.X, _sign.Y, _sign.Width, line), UiPalette.Hairline);
        batch.FillRectangle(new RectangleF(_sign.X, _sign.Bottom - line, _sign.Width, line), UiPalette.Hairline);
        batch.FillRectangle(new RectangleF(_sign.X, _sign.Y + line, line, _sign.Height - (line * 2f)), UiPalette.Hairline);
        batch.FillRectangle(new RectangleF(_sign.Right - line, _sign.Y + line, line, _sign.Height - (line * 2f)), UiPalette.Hairline);
        if (art is not null && art.TryGetItem(_baitId, out CompiledItemVectorArt? bait))
        {
            float icon = _scale.Round(Icon);
            Vector2 middle = new(_sign.X + _scale.Round(Pad) + (icon * 0.5f), _sign.Y + (_sign.Height * 0.5f));
            VectorRigRenderer.DrawItemIcon(batch, bait, middle, icon);
        }
    }

    /// <summary>Writes how many are left.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (_sign.Width <= 0f)
        {
            return;
        }

        spriteBatch.DrawOutlinedString(
            font, _text, _scale.Units(_textAt.X, _textAt.Y), _count > 0 ? UiPalette.TextPrimary : UiPalette.TextMuted, UiPalette.TextOutline, TextScale);
    }
}
