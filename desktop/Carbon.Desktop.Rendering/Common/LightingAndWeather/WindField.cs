// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>
/// The wind of one frame, shared by everything that sways (docs/art/look.md, one wind): a slow overall strength that rain
/// whips up, gust fronts that roll across the world from west to east (so a forest ripples rather than swaying in unison)
/// and a fast per-plant flutter. A value made once a frame from the server's time (<see cref="WindClock"/>) and the rain,
/// so every client sees one wind. It answers for places and for ages; nobody hands it a time.
/// </summary>
internal readonly record struct WindField
{
    // Every wave makes a whole number of turns in the period of the clock, so that its wrap is not seen.
    private const float Turn = MathF.Tau / WindClock.Period;

    /// <summary>How fast a gust front beats, in radians a second.</summary>
    public const float GustRate = 516f * Turn;

    /// <summary>Radians of a gust front per world unit east.</summary>
    public const float GustEast = 0.0045f;

    /// <summary>Radians of a gust front per world unit south.</summary>
    public const float GustSouth = 0.0015f;

    /// <summary>How fast a plant flutters, in radians a second.</summary>
    public const float FlutterRate = 1318f * Turn;

    private const float SwingRate = 716f * Turn;
    private const float BreezeRate = 63f * Turn;
    private const float SlowRate = 27f * Turn;
    private const float RainBoost = 1.1f;

    /// <summary>Initializes a new instance of the <see cref="WindField"/> struct.</summary>
    /// <param name="time">The wind's clock in seconds (<see cref="WindClock.Time"/>).</param>
    /// <param name="rain">Rain intensity, 0..1.</param>
    public WindField(float time, float rain)
    {
        this.Time = time;
        this.Rain = rain;
        this.Strength = StrengthAt(time, rain);
    }

    private WindField(float time, float rain, float strength)
    {
        this.Time = time;
        this.Rain = rain;
        this.Strength = strength;
    }

    /// <summary>
    /// Gets the same moment with no wind in it: what a room, a still screen or the player's settings leave of it. The rain
    /// stays; nothing leans, gusts or is carried.
    /// </summary>
    public WindField Sheltered => new(this.Time, this.Rain, 0f);

    /// <summary>Gets the wind's clock in seconds; the shader of the ground computes its gust from it.</summary>
    public float Time { get; }

    /// <summary>Gets the rain that whips the wind up, 0..1.</summary>
    public float Rain { get; }

    /// <summary>Gets the overall strength: about 0.3 calm to 1 breezy when dry, up to about 2 in a downpour.</summary>
    public float Strength { get; }

    /// <summary>Gets the gust front at a place, 0 (lull) to 1 (gust), travelling east at about 200 units a second.</summary>
    public float Gust(Vector2 position)
    {
        if (this.Strength <= 0f)
        {
            return 0f;
        }

        float wave = 0.5f + (0.5f * MathF.Sin((this.Time * GustRate) - (position.X * GustEast) - (position.Y * GustSouth)));
        return wave * wave;
    }

    /// <summary>
    /// Gets how far a canopy leans downwind (east, +x) in world units for a plant of the given size. Always leaning a
    /// little with the wind, swinging further in a gust, with a small flutter of its own.
    /// </summary>
    /// <param name="position">The plant's place.</param>
    /// <param name="scale">The plant's drawn scale (young trees sway less).</param>
    public float Sway(Vector2 position, float scale)
    {
        float flutter = MathF.Sin((this.Time * FlutterRate) + (position.X * 0.031f) + (position.Y * 0.017f));
        float swing = MathF.Sin((this.Time * SwingRate) + (position.X * 0.013f) + (position.Y * 0.007f));
        float gust = this.Gust(position);
        return this.Strength * scale * (0.6f + (1.9f * gust) + (0.9f * swing * (0.4f + gust)) + (0.3f * flutter));
    }

    /// <summary>
    /// Gets how hard the wind pushes what hangs or stands at a place, 0 to 1: <paramref name="calm"/> of the strength in a
    /// lull and <paramref name="share"/> more in a gust.
    /// </summary>
    public float Push(Vector2 position, float calm, float share) =>
        Math.Clamp(this.Strength * (calm + (share * this.Gust(position))), 0f, 1f);

    /// <summary>
    /// Gets how far east something light has been carried that left its place <paramref name="age"/> seconds ago and is
    /// taken along at <paramref name="speed"/> units a second in a wind of strength one.
    /// </summary>
    public float Carried(float speed, float age) =>
        this.Strength <= 0f ? 0f : speed * age * StrengthAt(this.Time - (age * 0.5f), this.Rain);

    private static float StrengthAt(float time, float rain)
    {
        float breeze = 0.62f + (0.24f * MathF.Sin(time * BreezeRate)) + (0.14f * MathF.Sin((time * SlowRate) + 1.7f));
        return breeze * (1f + (RainBoost * Math.Clamp(rain, 0f, 1f)));
    }
}
