// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Common.Labels;
using Carbon.App.Ui.Skin;
using Carbon.Contracts.Maps.Environment;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Primitives.Math;

namespace Carbon.App.Hud.Status.Clock;

/// <summary>
/// One plate of the right-hand HUD column (<see cref="RightColumnLayout.GetClockRect"/>: under the minimap, or at the
/// top-right corner when the minimap is hidden): a sun/moon dial, the world time, the calendar day and the player's tile.
/// A second line names the phase and the moon, only at night and during a night event.
/// All time, lunar, and event values come from the server; the widget holds no clock of its own and hides while offline.
/// </summary>
internal sealed class DayNightClockWidget
{
    private const float DialRadius = 12f;
    private const float DialInsetX = 19f;
    private const float TextX = 38f;
    private const float RightPadding = 8f;
    private const float GlyphScale = DialRadius / 17f;

    private static readonly ColorRgba s_ground = new(30, 41, 34, 255);
    private static readonly ColorRgba s_dialRim = new(148, 163, 184, 255);
    private static readonly ColorRgba s_sun = new(253, 224, 71, 255);
    private static readonly ColorRgba s_moon = new(226, 232, 240, 255);
    private static readonly ColorRgba s_bloodMoon = new(239, 68, 68, 255);
    private static readonly ColorRgba s_bloodMoonBorder = new(220, 38, 38, 255);
    private static readonly ColorRgba s_nightWarning = new(252, 129, 129, 255);
    private static readonly ColorRgba s_nightBorder = new(129, 98, 196, 255);
    private static readonly ColorRgba s_nightText = new(184, 168, 232, 255);
    private static readonly ColorRgba s_warningText = new(251, 146, 60, 255);
    private static readonly ColorRgba s_sunless = new(9, 11, 22, 255);
    private static readonly ColorRgba s_sunlessRim = new(84, 96, 122, 255);
    private static readonly ColorRgba s_sunlessHand = new(158, 168, 190, 255);

    // Where the hand of the sunless dial rests, clockwise from the top: between no two hours one knows.
    private const float SunlessHand = 3.9f;
    private const string NoHour = "--:--";

    private readonly CachedText _dayText = new();
    private readonly CachedText _nightText = new();

    /// <summary>Gets or sets how far the column is pushed down for a notice above the minimap (ADR-059).</summary>
    public float ColumnInset { get; set; }

    /// <summary>Gets how much taller than <see cref="RightColumnLayout.ClockHeight"/> the plate is for its second line.</summary>
    internal static float ExtraHeight(float? hour, bool? isNight, NightEventKind nightEvent, NightEventPhase nightEventPhase) =>
        hour is float h && ShowsSecondLine(WorldClock.GetPhase(h, isNight == true), nightEvent, nightEventPhase)
            ? RightColumnLayout.ClockNightLineHeight
            : 0f;

    private static bool ShowsSecondLine(DayPhase phase, NightEventKind nightEvent, NightEventPhase nightEventPhase) =>
        phase == DayPhase.Night || (nightEvent == NightEventKind.BloodMoon && nightEventPhase != NightEventPhase.None);

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        int viewportWidth,
        bool showMinimap,
        float? hour,
        bool? isNight,
        NightEventKind nightEvent,
        NightEventPhase nightEventPhase)
    {
        if (hour is null)
        {
            return;
        }

        RectangleF rect = this.GetPlate(viewportWidth, showMinimap, hour, isNight, nightEvent, nightEventPhase);
        ColorRgba accent = nightEvent == NightEventKind.BloodMoon && nightEventPhase != NightEventPhase.None
            ? s_bloodMoonBorder
            : isNight == true && !skin.Mood.IsSunless
                ? s_nightBorder
                : UiPalette.Ember;
        HudPlate.Draw(spriteBatch, skin, in rect, accent);
    }

    private RectangleF GetPlate(int viewportWidth, bool showMinimap, float? hour, bool? isNight, NightEventKind nightEvent, NightEventPhase nightEventPhase)
    {
        RectangleF rect = RightColumnLayout.GetClockRect(viewportWidth, showMinimap, this.ColumnInset);
        return new RectangleF(rect.X, rect.Y, rect.Width, rect.Height + ExtraHeight(hour, isNight, nightEvent, nightEventPhase));
    }

    public void DrawGeometry(
        GeometryBatch batch,
        int viewportWidth,
        bool showMinimap,
        float? hour,
        MoonPhase? moonPhase,
        NightEventKind nightEvent,
        NightEventPhase nightEventPhase,
        UnderworldMood mood = default)
    {
        if (hour is not float h)
        {
            return;
        }

        Vector2 c = this.GetDialCenter(viewportWidth, showMinimap);
        if (mood.IsSunless)
        {
            DrawSunlessDial(batch, c, in mood);
            return;
        }

        ColorRgba sky = GetSmoothSkyColor(h, nightEvent, nightEventPhase);
        batch.FillCircle(c, DialRadius, sky, 24);

        // The sun travels the upper half by day; the moon is opposite it, so it rides high at midnight.
        float angle = WorldClock.DialAngle(h);
        Vector2 sun = c + (new Vector2(MathF.Sin(angle), -MathF.Cos(angle)) * (DialRadius - (6f * GlyphScale)));
        Vector2 moon = c - (sun - c);
        if (sun.Y <= c.Y + 2f)
        {
            batch.FillCircle(sun, 4.6f * GlyphScale, s_sun, 14);
        }

        if (moon.Y <= c.Y + 2f)
        {
            bool isBlood = nightEvent == NightEventKind.BloodMoon && nightEventPhase != NightEventPhase.None;
            DrawMoonDisc(batch, moon, moonPhase ?? MoonPhase.FullMoon, sky, isBlood);
        }

        // Ground below the horizon, then the rim.
        Span<Vector2> ground = stackalloc Vector2[10];
        for (int i = 0; i < ground.Length; i++)
        {
            float a = MathF.PI * i / (ground.Length - 1);
            ground[i] = c + new Vector2(MathF.Cos(a) * DialRadius, MathF.Sin(a) * DialRadius);
        }

        batch.FillConvexPolygon(ground, s_ground);
        batch.DrawLine(c - new Vector2(DialRadius, 0f), c + new Vector2(DialRadius, 0f), s_dialRim, 1f);
        ColorRgba rimColor = nightEvent == NightEventKind.BloodMoon && nightEventPhase != NightEventPhase.None
            ? s_bloodMoonBorder
            : s_dialRim;
        batch.DrawCircle(c, DialRadius, rimColor, 24, 1.4f);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        int viewportWidth,
        bool showMinimap,
        float? hour,
        bool? isNight,
        int? dayNumber,
        MoonPhase? moonPhase,
        NightEventKind nightEvent,
        NightEventPhase nightEventPhase,
        Vector2 playerTile,
        UnderworldMood mood = default)
    {
        if (hour is not float h)
        {
            return;
        }

        RectangleF rect = RightColumnLayout.GetClockRect(viewportWidth, showMinimap, this.ColumnInset);
        ColorRgba outline = UiPalette.TextOutline;
        float textY = rect.Y + MathF.Floor((rect.Height - (font.LineHeight * UiMetrics.BodyScale)) * 0.5f);

        Span<char> time = stackalloc char[5];
        ReadOnlySpan<char> clock = mood.IsSunless ? NoHour : WorldClock.FormatTime(h, time);
        spriteBatch.DrawOutlinedString(font, clock, new Vector2(rect.X + TextX, textY), UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        float dayX = rect.X + TextX + font.MeasureString(clock, scale: UiMetrics.BodyScale).Width + 8f;

        Span<char> coordinates = stackalloc char[32];
        ReadOnlySpan<char> coords = TileCoordinateText.Format((int)MathF.Floor(playerTile.X), (int)MathF.Floor(playerTile.Y), coordinates);
        float coordsX = rect.Right - RightPadding - font.MeasureString(coords, scale: UiMetrics.CaptionScale).Width;
        float captionY = rect.Y + MathF.Floor((rect.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f);
        spriteBatch.DrawOutlinedString(font, coords, new Vector2(MathF.Floor(coordsX), captionY), UiPalette.TextMuted, outline, UiMetrics.CaptionScale);

        if (dayNumber is int day)
        {
            UiText.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                _dayText.Format("clock.day", TextArg.Ungrouped("day", day)),
                new Vector2(MathF.Floor(dayX), textY),
                coordsX - dayX - 6f,
                UiPalette.TextMuted,
                outline,
                UiMetrics.BodyScale);
        }

        DayPhase phase = WorldClock.GetPhase(h, isNight == true);
        if (!ShowsSecondLine(phase, nightEvent, nightEventPhase))
        {
            return;
        }

        bool bloodMoon = nightEvent == NightEventKind.BloodMoon && nightEventPhase != NightEventPhase.None;
        string line = !bloodMoon && mood.IsSunless
            ? GameText.Get("underworld.clock.no_sky")
            : bloodMoon
            ? GameText.Get(nightEventPhase == NightEventPhase.Active ? "clock.blood_moon_active_hint" : "clock.blood_moon_warning_hint")
            : moonPhase is MoonPhase moon
                ? _nightText.Format("clock.night_line", new TextArg("phase", GameText.Get(PhaseKey(phase))), new TextArg("moon", GameText.Get(MoonPhaseKey(moon))))
                : GameText.Get(PhaseKey(phase));
        ColorRgba color = !bloodMoon
            ? mood.IsSunless ? UiPalette.TextMuted : s_nightText
            : nightEventPhase == NightEventPhase.Active
                ? s_nightWarning
                : s_warningText;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            line,
            new Vector2(rect.X + TextX, rect.Bottom - 1f),
            rect.Width - TextX - RightPadding,
            color,
            outline,
            UiMetrics.CaptionScale);
    }

    // A dial with no sun and no moon in it: a dark face and one hand that trembles, more the greater the dread.
    private static void DrawSunlessDial(GeometryBatch batch, Vector2 c, in UnderworldMood mood)
    {
        batch.FillCircle(c, DialRadius, s_sunless, 24);
        batch.DrawCircle(c, DialRadius, s_sunlessRim, 24, 1.4f);
        float tremble = mood.StillMotion
            ? 0f
            : (MathF.Sin(mood.Seconds * 23f) + MathF.Sin(mood.Seconds * 37f)) * (0.04f + (0.08f * mood.Dread));
        (float sin, float cos) = MathF.SinCos(SunlessHand + tremble);
        batch.DrawLine(c, c + (new Vector2(sin, -cos) * (DialRadius - 3f)), s_sunlessHand, 1.5f);
        batch.FillRectangle(new RectangleF(c.X - 1f, c.Y - 1f, 2f, 2f), s_sunlessHand);
    }

    /// <summary>Gets the localization key of a phase name.</summary>
    internal static string PhaseKey(DayPhase phase) => phase switch
    {
        DayPhase.Dawn => "clock.phase.dawn",
        DayPhase.Day => "clock.phase.day",
        DayPhase.Dusk => "clock.phase.dusk",
        DayPhase.Night => "clock.phase.night",
        _ => "clock.phase.day",
    };

    /// <summary>Gets the localization key of a lunar phase name.</summary>
    internal static string MoonPhaseKey(MoonPhase phase) => phase switch
    {
        MoonPhase.FullMoon => "clock.moon.full",
        MoonPhase.WaningGibbous => "clock.moon.waning_gibbous",
        MoonPhase.LastQuarter => "clock.moon.last_quarter",
        MoonPhase.WaningCrescent => "clock.moon.waning_crescent",
        MoonPhase.NewMoon => "clock.moon.new",
        MoonPhase.WaxingCrescent => "clock.moon.waxing_crescent",
        MoonPhase.FirstQuarter => "clock.moon.first_quarter",
        MoonPhase.WaxingGibbous => "clock.moon.waxing_gibbous",
        _ => "clock.moon.full",
    };

    private Vector2 GetDialCenter(int viewportWidth, bool showMinimap)
    {
        RectangleF rect = RightColumnLayout.GetClockRect(viewportWidth, showMinimap, this.ColumnInset);
        return new Vector2(rect.X + DialInsetX, rect.Y + (rect.Height * 0.5f));
    }

    private static void DrawMoonDisc(GeometryBatch batch, Vector2 center, MoonPhase phase, ColorRgba sky, bool isBlood)
    {
        ColorRgba litColor = isBlood ? s_bloodMoon : s_moon;
        if (isBlood)
        {
            batch.FillCircle(center, 6.2f * GlyphScale, new ColorRgba(220, 38, 38, 70), 14);
        }

        if (phase == MoonPhase.NewMoon)
        {
            batch.FillCircle(center, 4.2f * GlyphScale, isBlood ? new ColorRgba(95, 20, 24, 255) : new ColorRgba(22, 26, 48, 255), 14);
            batch.DrawCircle(center, 4.2f * GlyphScale, isBlood ? s_bloodMoon : new ColorRgba(148, 163, 184, 175), 14, 1f);
            return;
        }

        batch.FillCircle(center, 4.2f * GlyphScale, litColor, 14);
        switch (phase)
        {
            case MoonPhase.WaningGibbous:
                batch.FillCircle(center + (new Vector2(-2.6f, -0.4f) * GlyphScale), 2.7f * GlyphScale, sky, 12);
                break;
            case MoonPhase.WaxingGibbous:
                batch.FillCircle(center + (new Vector2(2.6f, -0.4f) * GlyphScale), 2.7f * GlyphScale, sky, 12);
                break;
            case MoonPhase.LastQuarter:
                batch.FillCircle(center + (new Vector2(-2.0f, -0.4f) * GlyphScale), 3.6f * GlyphScale, sky, 12);
                break;
            case MoonPhase.FirstQuarter:
                batch.FillCircle(center + (new Vector2(2.0f, -0.4f) * GlyphScale), 3.6f * GlyphScale, sky, 12);
                break;
            case MoonPhase.WaningCrescent:
                batch.FillCircle(center + (new Vector2(-1.3f, -0.5f) * GlyphScale), 3.8f * GlyphScale, sky, 12);
                break;
            case MoonPhase.WaxingCrescent:
                batch.FillCircle(center + (new Vector2(1.3f, -0.5f) * GlyphScale), 3.8f * GlyphScale, sky, 12);
                break;
            case MoonPhase.FullMoon:
            case MoonPhase.NewMoon:
            default:
                break;
        }
    }

    private static ColorRgba GetSmoothSkyColor(float hour, NightEventKind nightEvent, NightEventPhase nightEventPhase)
    {
        if (nightEvent == NightEventKind.BloodMoon && nightEventPhase == NightEventPhase.Active)
        {
            return new ColorRgba(78, 16, 24, 255);
        }

        float h = DeterministicMath.WrapHour(hour);
        ReadOnlySpan<float> hours = [0f, 4.2f, 6.0f, 8.2f, 16.0f, 18.2f, 20.4f, 24f];
        ReadOnlySpan<ColorRgba> colors =
        [
            new(24, 26, 66, 255),
            new(28, 30, 74, 255),
            new(235, 134, 72, 255),
            new(96, 165, 250, 255),
            new(96, 165, 250, 255),
            new(206, 98, 118, 255),
            new(34, 30, 82, 255),
            new(24, 26, 66, 255),
        ];

        ColorRgba sampled = colors[^1];
        for (int i = 0; i + 1 < hours.Length; i++)
        {
            if (h <= hours[i + 1])
            {
                float t = (h - hours[i]) / (hours[i + 1] - hours[i]);
                ColorRgba a = colors[i];
                ColorRgba b = colors[i + 1];
                sampled = ColorRgba.MixOpaque(a, b, t);
                break;
            }
        }

        if (nightEvent == NightEventKind.BloodMoon && nightEventPhase == NightEventPhase.Warning)
        {
            sampled = ColorRgba.MixOpaque(sampled, new ColorRgba(168, 52, 56), 0.45f);
        }

        return sampled;
    }
}
