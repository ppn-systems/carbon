// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Simulation.Fishing;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>
/// The contest beside the hero (ADR-208 D9), an instrument of wood and brass in the world: it slides in, follows the
/// contest, flashes once as the fish is landed or lets the fish shoot out of it, and fades. It stands on the side away
/// from the water, above the bars and inside the window.
/// </summary>
internal sealed class FishFightRenderer
{
    // Lengths in layout units.
    private const float CellUnits = 2f;
    private const float WaterHeight = 168f;
    private const int LeastWater = 44;
    private const float Aside = 50f;
    private const float Margin = 8f;
    private const float BottomBars = 150f;
    private const float HintScale = 0.75f;
    private const float HintPad = 6f;
    private const float HintGap = 5f;

    // Seconds.
    private const float EnterSeconds = 0.18f;
    private const float WonSeconds = 0.5f;
    private const float LostSeconds = 0.45f;
    private const float LeaveSeconds = 0.13f;
    private const float FlashSeconds = 0.16f;

    // Cells the frame slides from, and the mark's step of the track that counts as a dart.
    private const int Slide = 9;
    private const float Dart = FishFightRule.Track * 0.008f;

    // How far the mark must go back before the fish turns about, and how long the turn takes.
    private const float TurnBack = FishFightRule.Track * 0.03f;
    private const float TurnSeconds = 0.14f;

    private static readonly ColorRgba s_flash = new(255, 252, 232, 190);
    private static readonly ColorRgba s_drop = new(186, 232, 244, 255);

    private RectangleF _plate;
    private FishFightView _fight;
    private OverlayScale _scale = OverlayScale.One;
    private Vector2 _origin;
    private float _cell = 2f;
    private int _water;
    private int _away = 1;
    private float _alpha;
    private float _ended;
    private float _time;
    private bool _running;
    private bool _won;
    private bool _lost;
    private ImpactFeelOptions _feel;
    private bool _plain;
    private int _heading = 1;
    private float _facing = 1f;
    private float _reach;

    private string _word = string.Empty;
    private string _key = string.Empty;
    private RectangleF _hint;
    private RectangleF _cap;
    private float _wordAt;
    private bool _hinted;

    /// <summary>Gets where the contest was last placed on screen; empty while none runs.</summary>
    public RectangleF Box => _running ? _plate : default;

    /// <summary>Places this frame's instrument.</summary>
    public void Layout(
        IWorldTerrainView terrain,
        CameraRig2D cameraRig,
        BitmapFont font,
        OverlayScale scale,
        int width,
        int height,
        FightMoment moment = default)
    {
        FishFightView fight = terrain.Fishing.Fight;
        _time = moment.Plain ? 0f : moment.Time;
        _feel = moment.Feel;
        _plain = moment.Plain;
        _running = fight.IsRunning;
        if (!_running)
        {
            this.Leave(terrain, moment.Dt);
            return;
        }

        bool fresh = !ReferenceEquals(_fight.Setup, fight.Setup);
        _fight = fight;
        this.Steer(fresh, moment);
        _ended = 0f;
        _won = false;
        _lost = false;
        _scale = scale;
        _cell = MathF.Max(2f, scale.Round(CellUnits));

        float margin = scale.Round(Margin);
        float floor = height - scale.Round(BottomBars);
        int around = (FightInstrument.Edge * 2) + FightInstrument.Crown;
        int room = (int)((floor - (margin * 2f)) / _cell) - around;
        _water = Math.Max(LeastWater, Math.Min((int)(scale.Round(WaterHeight) / _cell), room));
        float wide = FightInstrument.Width * _cell;
        float high = (_water + around) * _cell;

        Vector2 hero = cameraRig.Camera.WorldToScreen(terrain.LocalPlayerInterpolatedPosition);
        float tileSize = terrain.ChunkWorld.TileSize;
        float water = cameraRig.Camera.WorldToScreen(new Vector2((terrain.Fishing.View.TileX + 0.5f) * tileSize, 0f)).X;
        float aside = scale.Round(Aside);
        _away = water >= hero.X ? -1 : 1;
        float x = _away < 0 ? hero.X - aside - wide : hero.X + aside;
        x = Math.Clamp(x, margin, MathF.Max(margin, width - margin - wide));
        float y = Math.Clamp(hero.Y - (high * 0.55f), margin, MathF.Max(margin, floor - margin - high));
        _plate = new RectangleF(MathF.Floor(x), MathF.Floor(y), wide, high);

        // It slides out from the hero's side and fades in; with reduced motion it only fades.
        float entered = Math.Clamp((fight.Previous.Step + fight.Blend) / FishFightRule.StepsPerSecond / EnterSeconds, 0f, 1f);
        _alpha = Math.Clamp(entered * 1.6f, 0f, 1f);
        int slid = moment.Feel.ReduceMotion ? 0 : (int)MathF.Round((1f - UiMotion.EaseOutBack(entered)) * Slide);
        _origin = new Vector2(_plate.X - (slid * _away * _cell), _plate.Y + (FightInstrument.Crown * _cell));

        this.PlaceHint(font, fight, width, floor, margin);
    }

    /// <summary>Draws the frame, the water, the net, the fish, the gauge and the plate of the hint.</summary>
    public void DrawGeometry(GeometryBatch batch)
    {
        if (_alpha <= 0f)
        {
            return;
        }

        FightPen pen = new(batch, _origin, _cell, _alpha);
        FishFightSetup setup = _fight.Setup!;
        float perUnit = _water / (float)FishFightRule.Track;
        float share = _won ? 1f : _lost ? 0f : Math.Clamp(_fight.Gauge / FishFightRule.Full, 0f, 1f);
        bool covering = _won || (!_lost && _fight.IsCovering);

        FightInstrument.Frame(in pen, _water);
        FightInstrument.Water(in pen, _water, _time);
        int zone = Math.Max(6, (int)MathF.Round(setup.ZoneSize * perUnit));
        int zoneTop = Math.Clamp(
            FightInstrument.Edge + _water - (int)MathF.Round(_fight.Zone * perUnit) - zone,
            FightInstrument.Edge,
            FightInstrument.Edge + _water - zone);
        FightInstrument.Net(in pen, zoneTop, zone, covering);
        this.DrawFish(in pen, perUnit);

        // Near the goal a glint runs up the tube; near empty it pulses, or glows steadily with reduced flashes.
        int shimmer = share >= 0.8f && !_plain && !_feel.ReduceFlashes ? (int)(_time * 60f) % (_water + 20) : -1;
        float pulse = share >= 0.18f || _lost ? 0f
            : _plain || _feel.ReduceFlashes ? 0.6f
            : 0.55f + (0.45f * MathF.Sin(_time * 9f));
        FightInstrument.Gauge(in pen, _water, share, shimmer, pulse);

        if (_won)
        {
            this.DrawLanding(in pen);
        }

        if (_hinted)
        {
            this.DrawHintPlate(batch);
        }
    }

    /// <summary>Writes the hint: the word and the key in its cap.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (_alpha <= 0f || !_hinted)
        {
            return;
        }

        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(_alpha);
        float top = _cap.Y + ((_cap.Height - (font.LineHeight * HintScale * _scale.Pixels)) * 0.5f);
        spriteBatch.DrawOutlinedString(
            font, _word, _scale.Units(_wordAt, top), UiPalette.TextPrimary.WithAlphaFactor(_alpha), outline, HintScale);
        RectangleF cap = new(
            _cap.X / _scale.Pixels, _cap.Y / _scale.Pixels, _cap.Width / _scale.Pixels, _cap.Height / _scale.Pixels);
        UiKeyCap.DrawText(spriteBatch, font, _key, in cap, _alpha);
    }

    // The end of a contest, played out from what the server said of it: landed, lost, or simply broken off.
    private void Leave(IWorldTerrainView terrain, float dt)
    {
        _hinted = false;
        if (_alpha <= 0f || _fight.Setup is null)
        {
            _alpha = 0f;
            _fight = default;
            return;
        }

        FishingPhase phase = terrain.Fishing.View.Phase;
        _won = phase == FishingPhase.Caught;
        _lost = phase == FishingPhase.Lost;
        _ended += dt;
        float length = _won ? WonSeconds : _lost ? LostSeconds : LeaveSeconds;
        _alpha = _ended >= length ? 0f : Math.Clamp((length - _ended) / LeaveSeconds, 0f, 1f);
    }

    // The fish looks the way it swims, and keeps looking there until it clearly goes back: the furthest it has reached is
    // kept, and it turns only once the mark has come well away from it. It comes about over a few frames, not in one.
    private void Steer(bool fresh, in FightMoment moment)
    {
        float mark = _fight.Mark;
        if (fresh)
        {
            _heading = 1;
            _facing = 1f;
            _reach = mark;
        }

        if ((mark - _reach) * _heading >= 0f)
        {
            _reach = mark;
        }
        else if ((_reach - mark) * _heading >= TurnBack)
        {
            _heading = -_heading;
            _reach = mark;
        }

        float turned = moment.Feel.ReduceMotion ? 2f : moment.Dt * 2f / TurnSeconds;
        _facing += Math.Clamp(_heading - _facing, -turned, turned);
    }

    private void DrawFish(in FightPen pen, float perUnit)
    {
        bool dart = MathF.Abs(_fight.Current.Mark - _fight.Previous.Mark) >= Dart;
        int x = FightInstrument.WaterLeft + (FightInstrument.WaterWidth / 2);
        int point = FightInstrument.Edge + _water - (int)MathF.Round(_fight.Mark * perUnit);
        int y = Math.Clamp(
            point, FightInstrument.Edge + (FightArt.FishHeight / 2), FightInstrument.Edge + _water - (FightArt.FishHeight / 2));
        float beats = dart || _lost ? 10f : 4f;
        int beat = ((int)(_time * beats) & 1) == 0 ? -1 : 1;
        float facing = _facing;

        // A lost fish shoots up out of the track, away from the hero.
        if (_lost && !_feel.ReduceMotion)
        {
            float gone = _ended * _ended;
            x += (int)(gone * 200f) * _away;
            y -= (int)(gone * 260f);
            facing = 1f;
        }
        else
        {
            FightInstrument.Point(in pen, point);
        }

        FightArt.Fish(in pen, x, y, facing, beat);
    }

    // One flash over the water, and a few drops thrown off the surface.
    private void DrawLanding(in FightPen pen)
    {
        float flash = _feel.ScaleFlash(Math.Clamp(1f - (_ended / FlashSeconds), 0f, 1f));
        if (flash > 0f)
        {
            pen.Fill(
                FightInstrument.WaterLeft, FightInstrument.Edge, FightInstrument.WaterWidth, _water, s_flash.WithAlphaFactor(flash));
        }

        if (_plain || _feel.ReduceMotion)
        {
            return;
        }

        for (int drop = 0; drop < 8; drop++)
        {
            float side = (drop - 3.5f) / 3.5f;
            float speed = 46f + (drop % 3 * 14f);
            int x = FightInstrument.WaterLeft + (FightInstrument.WaterWidth / 2) + (int)(side * (4f + (_ended * 36f)));
            int y = FightInstrument.Edge - (int)((_ended * speed) - (_ended * _ended * 110f));
            pen.Fill(x, y, 1, 2, s_drop);
        }
    }

    // The word and the key, on a plate under the frame; over it where the bars leave no room.
    private void PlaceHint(BitmapFont font, in FishFightView fight, int width, float floor, float margin)
    {
        // The one thing to know is said while the gauge cannot drain yet, and a while after.
        _hinted = fight.Current.Step < fight.Setup!.GraceSteps * 3;
        if (!_hinted)
        {
            return;
        }

        _word = GameText.Get("fishing.fight_hint");
        _key = GameText.KeyName(GameAction.Attack);
        float word = _scale.Span(font.MeasureString(_word, TextLayoutOptions.Default, HintScale).Width);
        float cap = _scale.Round(UiKeyCap.Measure(font, _key));
        float capHeight = _scale.Round(UiKeyCap.Height);
        float pad = _scale.Round(HintPad);
        float gap = _scale.Round(HintGap);
        float wide = word + cap + gap + (pad * 2f);
        float high = capHeight + (pad * 2f * 0.6f);
        float x = MathF.Floor(Math.Clamp(_plate.X + ((_plate.Width - wide) * 0.5f), margin, MathF.Max(margin, width - margin - wide)));
        float under = _plate.Bottom + gap;
        float y = MathF.Floor(under + high <= floor ? under : MathF.Max(margin, _plate.Y - high - gap));
        _hint = new RectangleF(x, y, wide, MathF.Ceiling(high));
        _wordAt = x + pad;
        _cap = new RectangleF(x + pad + word + gap, y + MathF.Floor((_hint.Height - capHeight) * 0.5f), cap, capHeight);
    }

    private void DrawHintPlate(GeometryBatch batch)
    {
        float line = _scale.Line(1f);
        batch.FillRectangle(_hint, UiPalette.PlateGlass.WithAlphaFactor(_alpha));
        ColorRgba hairline = UiPalette.Hairline.WithAlphaFactor(_alpha);
        batch.FillRectangle(new RectangleF(_hint.X, _hint.Y, _hint.Width, line), hairline);
        batch.FillRectangle(new RectangleF(_hint.X, _hint.Bottom - line, _hint.Width, line), hairline);
        batch.FillRectangle(new RectangleF(_hint.X, _hint.Y + line, line, _hint.Height - (line * 2f)), hairline);
        batch.FillRectangle(new RectangleF(_hint.Right - line, _hint.Y + line, line, _hint.Height - (line * 2f)), hairline);
        batch.FillRectangle(_cap, UiPalette.ButtonFill.WithAlphaFactor(_alpha));
        batch.FillRectangle(new RectangleF(_cap.X, _cap.Y, _cap.Width, line), UiPalette.ButtonLight.WithAlphaFactor(_alpha));
        batch.FillRectangle(
            new RectangleF(_cap.X, _cap.Bottom - (line * 2f), _cap.Width, line * 2f), UiPalette.ButtonLip.WithAlphaFactor(_alpha));
    }
}
