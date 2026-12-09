// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Clock;

/// <summary>
/// Compact sun/moon dial with the world time, calendar day, moon phase, and Blood Moon warning in the right-hand HUD column
/// (<see cref="HudLayout.GetClockRect"/>: under the minimap, or at the top-right corner when the minimap is hidden).
/// All time, lunar, and event values come from the server; the widget holds no clock of its own and hides while offline.
/// </summary>
internal sealed class DayNightClockWidget
{
    private const float DialRadius = 17f;

    private static readonly ColorRgba s_ground = new(30, 41, 34, 255);
    private static readonly ColorRgba s_dialRim = new(148, 163, 184, 255);
    private static readonly ColorRgba s_sun = new(253, 224, 71, 255);
    private static readonly ColorRgba s_moon = new(226, 232, 240, 255);
    private static readonly ColorRgba s_bloodMoon = new(239, 68, 68, 255);
    private static readonly ColorRgba s_bloodMoonBorder = new(220, 38, 38, 255);
    private static readonly ColorRgba s_nightWarning = new(252, 129, 129, 255);
    private static readonly ColorRgba s_nightBorder = new(129, 98, 196, 255);
    private static readonly ColorRgba s_warningText = new(251, 146, 60, 255);

    private readonly CachedText _dayPhaseText = new();

    /// <summary>Gets or sets how far the column is pushed down for a notice above the minimap (ADR-059).</summary>
    public float ColumnInset { get; set; }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, bool showMinimap, float? hour, bool? isNight) =>
        this.DrawSkin(spriteBatch, skin, viewportWidth, showMinimap, hour, isNight, NightEventKind.None, NightEventPhase.None);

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

        RectangleF rect = HudLayout.GetClockRect(viewportWidth, showMinimap, this.ColumnInset);
        ColorRgba border = nightEvent == NightEventKind.BloodMoon && nightEventPhase != NightEventPhase.None
            ? s_bloodMoonBorder
            : isNight == true
                ? s_nightBorder
                : UiPalette.BorderOuter;
        skin.DrawCard(spriteBatch, in rect, border, bodyAlpha: 236);
    }

    public void DrawGeometry(GeometryBatch batch, int viewportWidth, bool showMinimap, float? hour, bool? isNight) =>
        this.DrawGeometry(batch, viewportWidth, showMinimap, hour, isNight, null, NightEventKind.None, NightEventPhase.None);

    public void DrawGeometry(
        GeometryBatch batch,
        int viewportWidth,
        bool showMinimap,
        float? hour,
        bool? isNight,
        MoonPhase? moonPhase,
        NightEventKind nightEvent,
        NightEventPhase nightEventPhase)
    {
        if (hour is not float h)
        {
            return;
        }

        Vector2 c = this.GetDialCenter(viewportWidth, showMinimap);
        ColorRgba sky = GetSmoothSkyColor(h, nightEvent, nightEventPhase);
        batch.FillCircle(c, DialRadius, sky, 24);

        // The sun travels the upper half by day; the moon is opposite it, so it rides high at midnight.
        float angle = WorldClock.DialAngle(h);
        Vector2 sun = c + (new Vector2(MathF.Sin(angle), -MathF.Cos(angle)) * (DialRadius - 6f));
        Vector2 moon = c - (sun - c);
        if (sun.Y <= c.Y + 2f)
        {
            batch.FillCircle(sun, 4.6f, s_sun, 14);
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

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth, bool showMinimap, float? hour, bool? isNight) =>
        this.DrawText(spriteBatch, font, viewportWidth, showMinimap, hour, isNight, null, null, NightEventKind.None, NightEventPhase.None);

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
        NightEventPhase nightEventPhase)
    {
        if (hour is not float h)
        {
            return;
        }

        RectangleF rect = HudLayout.GetClockRect(viewportWidth, showMinimap, this.ColumnInset);
        ColorRgba outline = UiPalette.TextOutline;
        DayPhase phase = WorldClock.GetPhase(h, isNight == true);
        string? secondLineText = ResolveSecondLineText(phase, moonPhase, nightEvent, nightEventPhase);
        float textX = rect.X + 48f;
        float textW = rect.Right - textX - 8f;
        float firstY = string.IsNullOrEmpty(secondLineText) ? rect.Y + MathF.Floor((rect.Height - 16f) * 0.5f) : rect.Y + 8f;

        Span<char> time = stackalloc char[5];
        ReadOnlySpan<char> clock = WorldClock.FormatTime(h, time);
        spriteBatch.DrawOutlinedString(font, clock, new Vector2(textX, firstY), UiPalette.TextPrimary, outline, 1, 1f);
        float clockW = font.MeasureString(clock, scale: 1f).Width;
        const float phaseScale = 0.88f;
        string rightLabel = dayNumber is int day
            ? _dayPhaseText.Format("clock.day_phase", new TextArg("day", day), new TextArg("phase", GameText.Get(PhaseKey(phase))))
            : GameText.Get(PhaseKey(phase));
        ColorRgba phaseColor = nightEvent == NightEventKind.BloodMoon && nightEventPhase == NightEventPhase.Active
            ? s_bloodMoon
            : phase == DayPhase.Night
                ? s_nightBorder
                : UiPalette.TextWarm;
        spriteBatch.DrawOutlinedString(
            font,
            NineSliceUiSkin.TruncateToWidth(font, rightLabel, textW - clockW - 6f, phaseScale),
            new Vector2(textX + clockW + 6f, firstY),
            phaseColor,
            outline,
            1,
            phaseScale);

        if (!string.IsNullOrEmpty(secondLineText))
        {
            const float hintScale = 0.82f;
            ColorRgba secondColor = nightEvent == NightEventKind.BloodMoon && nightEventPhase == NightEventPhase.Active
                ? s_nightWarning
                : nightEvent == NightEventKind.BloodMoon && nightEventPhase == NightEventPhase.Warning
                    ? s_warningText
                    : phase == DayPhase.Night
                        ? s_nightWarning
                        : phase == DayPhase.Dusk
                            ? UiPalette.TextWarm
                            : UiPalette.TextMuted;
            spriteBatch.DrawOutlinedString(
                font,
                NineSliceUiSkin.TruncateToWidth(font, secondLineText, textW, hintScale),
                new Vector2(textX, rect.Y + 29f),
                secondColor,
                outline,
                1,
                hintScale);
        }
    }

    /// <summary>Gets the second-line hint key: night is coming at dusk, monsters are stronger at night, none by day.</summary>
    internal static string? HintKey(DayPhase phase) => phase switch
    {
        DayPhase.Dusk => "clock.dusk_hint",
        DayPhase.Night => "clock.night_hint",
        DayPhase.Dawn => null,
        DayPhase.Day => null,
        _ => null,
    };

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

    private static string? ResolveSecondLineText(
        DayPhase phase,
        MoonPhase? moonPhase,
        NightEventKind nightEvent,
        NightEventPhase nightEventPhase)
    {
        if (nightEvent == NightEventKind.BloodMoon)
        {
            if (nightEventPhase == NightEventPhase.Active)
            {
                return GameText.Get("clock.blood_moon_active_hint");
            }

            if (nightEventPhase == NightEventPhase.Warning)
            {
                return GameText.Get("clock.blood_moon_warning_hint");
            }
        }

        if (phase == DayPhase.Night && moonPhase is MoonPhase activeMoon)
        {
            return GameText.Get(MoonPhaseKey(activeMoon));
        }

        string? hintKey = HintKey(phase);
        if (hintKey is not null)
        {
            return GameText.Get(hintKey);
        }

        return moonPhase is MoonPhase dayMoon ? GameText.Get(MoonPhaseKey(dayMoon)) : null;
    }

    private Vector2 GetDialCenter(int viewportWidth, bool showMinimap)
    {
        RectangleF rect = HudLayout.GetClockRect(viewportWidth, showMinimap, this.ColumnInset);
        return new Vector2(rect.X + 25f, rect.Y + (rect.Height * 0.5f));
    }

    private static void DrawMoonDisc(GeometryBatch batch, Vector2 center, MoonPhase phase, ColorRgba sky, bool isBlood)
    {
        ColorRgba litColor = isBlood ? s_bloodMoon : s_moon;
        if (isBlood)
        {
            batch.FillCircle(center, 6.2f, new ColorRgba(220, 38, 38, 70), 14);
        }

        if (phase == MoonPhase.NewMoon)
        {
            batch.FillCircle(center, 4.2f, isBlood ? new ColorRgba(95, 20, 24, 255) : new ColorRgba(22, 26, 48, 255), 14);
            batch.DrawCircle(center, 4.2f, isBlood ? s_bloodMoon : new ColorRgba(148, 163, 184, 175), 14, 1f);
            return;
        }

        batch.FillCircle(center, 4.2f, litColor, 14);
        switch (phase)
        {
            case MoonPhase.WaningGibbous:
                batch.FillCircle(center + new Vector2(-2.6f, -0.4f), 2.7f, sky, 12);
                break;
            case MoonPhase.WaxingGibbous:
                batch.FillCircle(center + new Vector2(2.6f, -0.4f), 2.7f, sky, 12);
                break;
            case MoonPhase.LastQuarter:
                batch.FillCircle(center + new Vector2(-2.0f, -0.4f), 3.6f, sky, 12);
                break;
            case MoonPhase.FirstQuarter:
                batch.FillCircle(center + new Vector2(2.0f, -0.4f), 3.6f, sky, 12);
                break;
            case MoonPhase.WaningCrescent:
                batch.FillCircle(center + new Vector2(-1.3f, -0.5f), 3.8f, sky, 12);
                break;
            case MoonPhase.WaxingCrescent:
                batch.FillCircle(center + new Vector2(1.3f, -0.5f), 3.8f, sky, 12);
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

        float h = WorldClock.Wrap(hour);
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
                sampled = new ColorRgba(
                    (byte)(a.R + ((b.R - a.R) * t)),
                    (byte)(a.G + ((b.G - a.G) * t)),
                    (byte)(a.B + ((b.B - a.B) * t)),
                    255);
                break;
            }
        }

        if (nightEvent == NightEventKind.BloodMoon && nightEventPhase == NightEventPhase.Warning)
        {
            sampled = new ColorRgba(
                (byte)(sampled.R + ((168 - sampled.R) * 0.45f)),
                (byte)(sampled.G + ((52 - sampled.G) * 0.45f)),
                (byte)(sampled.B + ((56 - sampled.B) * 0.45f)),
                255);
        }

        return sampled;
    }
}
