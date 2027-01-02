// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Ui.Skin;

/// <summary>
/// How uneasy the interface is (docs/art/hud-ui.md, "Under the ground"): the one value that plates, frames, the screen's
/// edge, the map, the clock and the death screen read. The skin carries it (<see cref="NineSliceUiSkin.Mood"/>), so no
/// widget asks where the hero is. It only darkens and cools the colours of <see cref="UiPalette"/>; text, values and places
/// are never touched. <see cref="Neutral"/> is the interface as it is everywhere else.
/// </summary>
public readonly record struct UnderworldMood
{
    /// <summary>Seconds one breath of the screen's edge takes.</summary>
    public const float BreathSeconds = 9f;

    // The share of red, green and blue the glass keeps when the mood has fully set in: colder, and darker.
    private const float RedKept = 0.6f;
    private const float GreenKept = 0.78f;
    private const float BlueKept = 0.98f;

    // The glass closes a little, so that what lies behind it brightens it less.
    private const float AlphaGained = 0.25f;

    // What dread takes from a plate: its colour, and a part of what light it had.
    private const float DreadDrains = 0.65f;
    private const float DreadDarkens = 0.3f;

    // The dread at which the coal starts to die, the span over which it does, and what is left of it.
    private const float DyingFrom = 0.4f;
    private const float DyingOver = 0.5f;
    private const float DeadGlow = 0.12f;
    private const float LiveCells = 0.13f;

    // How long one step of the coal's burning lasts, in seconds.
    private const float CoalSeconds = 0.7f;

    /// <summary>Gets the interface as it is above ground.</summary>
    public static UnderworldMood Neutral => default;

    /// <summary>Initializes a new instance of the <see cref="UnderworldMood"/> struct.</summary>
    /// <param name="depth">How far the mood has set in, 0 to 1.</param>
    /// <param name="dread">How afraid the place is, 0 to 1; 0 while <paramref name="depth"/> is 0.</param>
    /// <param name="seconds">The clock of what moves.</param>
    /// <param name="stillMotion">Reduce Motion: nothing breathes, creeps or trembles.</param>
    /// <param name="steadyLight">Reduce Flashes: the ember line burns evenly.</param>
    public UnderworldMood(float depth, float dread, float seconds = 0f, bool stillMotion = false, bool steadyLight = false)
    {
        this.Depth = Math.Clamp(depth, 0f, 1f);
        this.Dread = this.Depth > 0f ? Math.Clamp(dread, 0f, 1f) : 0f;
        this.Seconds = seconds;
        this.StillMotion = stillMotion;
        this.SteadyLight = steadyLight;
    }

    /// <summary>Gets how far the mood has set in, 0 to 1.</summary>
    public float Depth { get; }

    /// <summary>Gets how afraid the place is, 0 to 1.</summary>
    public float Dread { get; }

    /// <summary>Gets the clock of what moves.</summary>
    public float Seconds { get; }

    /// <summary>Gets whether nothing breathes, creeps or trembles.</summary>
    public bool StillMotion { get; }

    /// <summary>Gets whether the ember line burns evenly.</summary>
    public bool SteadyLight { get; }

    /// <summary>Gets whether the interface is as it is above ground.</summary>
    public bool IsNeutral => this.Depth <= 0f;

    /// <summary>Gets whether no sun is over the interface: the clock then tells no hour, and the maps take no daylight.</summary>
    public bool IsSunless => this.Depth >= 0.5f;

    /// <summary>
    /// Gets the breath of the dark, -1 to 1: one slow wave, and 0 where nothing may move.
    /// </summary>
    public float Breath => this.StillMotion || this.IsNeutral ? 0f : MathF.Sin(this.Seconds * MathF.Tau / BreathSeconds);

    /// <summary>Gets a glass of the palette, colder and darker by how far the mood has set in.</summary>
    public ColorRgba Glass(ColorRgba glass)
    {
        if (this.IsNeutral)
        {
            return glass;
        }

        ColorRgba cold = this.Drain(new ColorRgba(
            Kept(glass.R, RedKept, this.Depth),
            Kept(glass.G, GreenKept, this.Depth),
            Kept(glass.B, BlueKept, this.Depth),
            (byte)MathF.Round(glass.A + ((255 - glass.A) * AlphaGained * this.Depth))));

        // Dread only ever darkens, so that no text reads worse for it.
        float kept = 1f - (DreadDarkens * this.Dread * this.Depth);
        return new ColorRgba(
            (byte)MathF.Round(cold.R * kept), (byte)MathF.Round(cold.G * kept), (byte)MathF.Round(cold.B * kept), cold.A);
    }

    /// <summary>
    /// Gets a colour of a plate with the life gone out of it by dread: towards its own grey. Never for text, a bar or a mark.
    /// </summary>
    public ColorRgba Drain(ColorRgba color)
    {
        float gone = DreadDrains * this.Dread * this.Depth;
        if (gone <= 0f)
        {
            return color;
        }

        float grey = (0.2126f * color.R) + (0.7152f * color.G) + (0.0722f * color.B);
        return new ColorRgba(
            (byte)MathF.Round(color.R + ((grey - color.R) * gone)),
            (byte)MathF.Round(color.G + ((grey - color.G) * gone)),
            (byte)MathF.Round(color.B + ((grey - color.B) * gone)),
            color.A);
    }

    /// <summary>
    /// Gets one cell of the ember line, which burns low and uneven like a coal; <paramref name="ember"/> itself above ground.
    /// </summary>
    /// <param name="ember">The colour the line has above ground.</param>
    /// <param name="cell">Which cell of the line, counted from its left.</param>
    public ColorRgba Coal(ColorRgba ember, int cell)
    {
        if (this.IsNeutral)
        {
            return ember;
        }

        // Even: one low glow. Uneven: every cell drifts between two glows of its own, never in step with its neighbours.
        float burn = 0.5f;
        if (!this.SteadyLight)
        {
            float at = (this.Seconds / CoalSeconds) + (Noise(cell, 0) * 8f);
            int step = (int)MathF.Floor(at);
            float along = at - step;
            along = along * along * (3f - (2f * along));
            burn = (Noise(cell, step) * (1f - along)) + (Noise(cell, step + 1) * along);
        }

        // The hotter a cell the nearer its own colour. With high dread the coal is nearly out, and here and there one cell
        // still glows; under Reduce Flashes it sinks evenly instead.
        float glow = (0.22f + (0.68f * burn)) * (1f - (0.3f * this.Dread));
        float dying = Math.Clamp((this.Dread - DyingFrom) / DyingOver, 0f, 1f);
        if (dying > 0f)
        {
            float low = !this.SteadyLight && Noise(cell, -1) < LiveCells ? 0.75f + (0.25f * burn) : DeadGlow;
            glow += (low - glow) * dying;
        }

        glow = 1f + ((glow - 1f) * this.Depth);
        return new ColorRgba(
            (byte)MathF.Round(ember.R * glow),
            (byte)MathF.Round(ember.G * glow * (0.75f + (0.25f * glow))),
            (byte)MathF.Round(ember.B * glow),
            ember.A);
    }

    private static byte Kept(byte channel, float share, float depth) => (byte)MathF.Round(channel * (1f + ((share - 1f) * depth)));

    // A repeatable value in 0..1 for a cell and a step; client-only looks, no world seed.
    private static float Noise(int cell, int step)
    {
        uint hash = unchecked(((uint)cell * 0x9E3779B1u) ^ ((uint)step * 0x85EBCA77u));
        hash ^= hash >> 15;
        hash = unchecked(hash * 0x2C1B3C6Du);
        hash ^= hash >> 13;
        return (hash & 0xFFFF) / 65535f;
    }
}
