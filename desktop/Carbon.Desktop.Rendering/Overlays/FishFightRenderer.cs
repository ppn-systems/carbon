// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Fishing;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Simulation.Fishing;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The contest beside the hero (ADR-208 D9): the track with the zone and the fish mark, and the gauge next to it, in hard
/// pixels on the glass of the HUD. It stands on the side away from the water, above the bars and inside the window.
/// </summary>
internal sealed class FishFightRenderer
{
    // Lengths in layout units.
    private const float TrackWidth = 22f;
    private const float TrackHeight = 168f;
    private const float LeastHeight = 90f;
    private const float GaugeWidth = 7f;
    private const float Gap = 3f;
    private const float Pad = 4f;
    private const float Aside = 30f;
    private const float Margin = 8f;
    private const float BottomBars = 150f;
    private const float HintScale = 0.75f;
    private const float FishWidth = 16f;
    private const float FishHeight = 8f;

    private static readonly ColorRgba s_water = new(16, 34, 58, 235);
    private static readonly ColorRgba s_zone = new(92, 200, 96, 230);
    private static readonly ColorRgba s_zoneEdge = new(196, 246, 160, 255);
    private static readonly ColorRgba s_zoneOff = new(92, 200, 96, 130);
    private static readonly ColorRgba s_fish = new(255, 176, 66, 255);
    private static readonly ColorRgba s_fishEdge = new(70, 34, 8, 255);
    private static readonly ColorRgba s_low = new(232, 72, 60, 255);
    private static readonly ColorRgba s_middle = new(242, 190, 58, 255);
    private static readonly ColorRgba s_high = new(108, 214, 98, 255);

    private RectangleF _plate;
    private RectangleF _track;
    private RectangleF _gauge;
    private FishFightView _fight;
    private OverlayScale _scale = OverlayScale.One;
    private string _hint = string.Empty;
    private Vector2 _hintAt;
    private bool _hinted;

    /// <summary>Gets where the contest was last placed on screen; empty while none runs.</summary>
    public RectangleF Box => _fight.IsRunning ? _plate : default;

    /// <summary>Places this frame's track.</summary>
    public void Layout(IWorldReadModel world, CameraRig2D cameraRig, BitmapFont font, OverlayScale scale, int width, int height)
    {
        _fight = world.Fishing.Fight;
        if (!_fight.IsRunning)
        {
            return;
        }

        _scale = scale;
        float margin = scale.Round(Margin);
        float pad = scale.Round(Pad);
        float wide = (pad * 2f) + scale.Round(TrackWidth) + scale.Round(Gap) + scale.Round(GaugeWidth);
        float floor = height - scale.Round(BottomBars);
        float high = MathF.Max(scale.Round(LeastHeight), MathF.Min(scale.Round(TrackHeight), floor - (margin * 2f) - (pad * 2f))) + (pad * 2f);

        Vector2 hero = cameraRig.Camera.WorldToScreen(world.LocalPlayerInterpolatedPosition);
        float tileSize = world.ChunkWorld.TileSize;
        float water = cameraRig.Camera.WorldToScreen(new Vector2((world.Fishing.View.TileX + 0.5f) * tileSize, 0f)).X;
        float aside = scale.Round(Aside);
        float x = water >= hero.X ? hero.X - aside - wide : hero.X + aside;
        x = Math.Clamp(x, margin, MathF.Max(margin, width - margin - wide));
        float y = Math.Clamp(hero.Y - (high * 0.6f), margin, MathF.Max(margin, floor - margin - high));

        _plate = new RectangleF(MathF.Floor(x), MathF.Floor(y), wide, high);
        _track = new RectangleF(_plate.X + pad, _plate.Y + pad, scale.Round(TrackWidth), high - (pad * 2f));
        _gauge = new RectangleF(_track.Right + scale.Round(Gap), _track.Y, scale.Round(GaugeWidth), _track.Height);

        // The one thing to know is said while the gauge cannot drain yet, and a while after.
        _hinted = _fight.Current.Step < _fight.Setup!.GraceSteps * 3;
        if (_hinted)
        {
            _hint = GameText.Get("fishing.fight_hint");
            TextMeasureOutcome size = font.MeasureString(_hint, TextLayoutOptions.Default, HintScale);
            float textWidth = scale.Span(size.Width);
            float textHeight = scale.Span(size.Height);
            // Under the track, clear of the name over the hero; above it where the bars leave no room.
            float under = _plate.Bottom + pad;
            _hintAt = new Vector2(
                Math.Clamp(_plate.X + (_plate.Width * 0.5f) - (textWidth * 0.5f), margin, MathF.Max(margin, width - margin - textWidth)),
                under + textHeight <= floor ? under : MathF.Max(margin, _plate.Y - textHeight - scale.Round(Gap)));
        }
    }

    /// <summary>Draws the track, the zone, the mark and the gauge.</summary>
    public void DrawGeometry(GeometryBatch batch)
    {
        if (!_fight.IsRunning)
        {
            return;
        }

        float line = _scale.Line(1f);
        batch.FillRectangle(_plate, UiPalette.PlateGlass);
        Frame(batch, _plate, line, UiPalette.Hairline);
        batch.FillRectangle(_track, s_water);

        float unit = _track.Height / FishFightRule.Track;
        bool covering = _fight.IsCovering;
        float zoneHeight = MathF.Round(_fight.Setup!.ZoneSize * unit);
        float zoneTop = MathF.Round(_track.Bottom - (_fight.Zone * unit)) - zoneHeight;
        RectangleF zone = new(_track.X, zoneTop, _track.Width, zoneHeight);
        batch.FillRectangle(zone, covering ? s_zone : s_zoneOff);
        Frame(batch, zone, line, covering ? s_zoneEdge : s_zone);

        float markY = MathF.Round(_track.Bottom - (_fight.Mark * unit));
        this.Fish(batch, new Vector2(_track.X + (_track.Width * 0.5f), Math.Clamp(markY, _track.Y, _track.Bottom)));

        float share = Math.Clamp(_fight.Gauge / FishFightRule.Full, 0f, 1f);
        float filled = MathF.Round(_gauge.Height * share);
        batch.FillRectangle(_gauge, s_water);
        batch.FillRectangle(
            new RectangleF(_gauge.X, _gauge.Bottom - filled, _gauge.Width, filled),
            share < 0.25f ? s_low : share < 0.65f ? s_middle : s_high);
        Frame(batch, _gauge, line, UiPalette.Hairline);
    }

    /// <summary>Writes the hint.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (_fight.IsRunning && _hinted)
        {
            spriteBatch.DrawOutlinedString(font, _hint, _scale.Units(_hintAt.X, _hintAt.Y), UiPalette.TextPrimary, UiPalette.TextOutline, HintScale);
        }
    }

    // A little fish seen from the side, in blocks: a body and a forked tail, dark around so it stands on the zone.
    private void Fish(GeometryBatch batch, Vector2 at)
    {
        float cell = _scale.Line(1f);
        float halfWidth = MathF.Round(_scale.Round(FishWidth) * 0.5f);
        float halfHeight = MathF.Round(_scale.Round(FishHeight) * 0.5f);
        float x = MathF.Round(at.X - halfWidth);
        float y = at.Y - halfHeight;
        float body = MathF.Round(halfWidth * 1.4f);
        RectangleF trunk = new(x, y, body, halfHeight * 2f);
        RectangleF tail = new(x + body, y + cell, (halfWidth * 2f) - body, (halfHeight * 2f) - (cell * 2f));
        batch.FillRectangle(new RectangleF(trunk.X - cell, trunk.Y - cell, trunk.Width + (cell * 2f), trunk.Height + (cell * 2f)), s_fishEdge);
        batch.FillRectangle(new RectangleF(tail.X, tail.Y - cell, tail.Width + cell, tail.Height + (cell * 2f)), s_fishEdge);
        batch.FillRectangle(trunk, s_fish);
        batch.FillRectangle(tail, s_fish);
        batch.FillRectangle(new RectangleF(x + (cell * 2f), y + (cell * 2f), cell * 2f, cell * 2f), s_fishEdge);
    }

    private static void Frame(GeometryBatch batch, in RectangleF box, float line, ColorRgba color)
    {
        batch.FillRectangle(new RectangleF(box.X, box.Y, box.Width, line), color);
        batch.FillRectangle(new RectangleF(box.X, box.Bottom - line, box.Width, line), color);
        batch.FillRectangle(new RectangleF(box.X, box.Y + line, line, box.Height - (line * 2f)), color);
        batch.FillRectangle(new RectangleF(box.Right - line, box.Y + line, line, box.Height - (line * 2f)), color);
    }
}
