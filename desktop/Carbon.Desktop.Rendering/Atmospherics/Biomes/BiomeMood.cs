// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.PostProcessing;

namespace Carbon.Desktop.Rendering.Atmospherics.Biomes;

/// <summary>
/// How a biome changes the light and air (docs/art/graphics-quality.md). Every colour factor multiplies what the hour and
/// weather give (<see cref="TimeOfDayGrading"/>), so one is no change. Cosmetic only.
/// </summary>
/// <param name="Gain">Factor on the grade's gain, per channel (0.92..1.08).</param>
/// <param name="Lift">Factor on the grade's lift (shadow tint), per channel.</param>
/// <param name="Saturation">Factor on the grade's saturation (0.85..1.12).</param>
/// <param name="AmbientTint">Factor on the ambient light, per channel.</param>
/// <param name="HazeColor">Haze colour, 0..1.</param>
/// <param name="HazeDensity">How thick the haze is, 0..1 of its largest opacity.</param>
public readonly record struct BiomeMood(Vector3 Gain, Vector3 Lift, float Saturation, Vector3 AmbientTint, Vector3 HazeColor, float HazeDensity)
{
    /// <summary>Gets the mood that changes nothing.</summary>
    public static BiomeMood Neutral { get; } = new(Vector3.One, Vector3.One, 1f, Vector3.One, Vector3.Zero, 0f);

    /// <summary>Applies the mood to the hour's grade.</summary>
    /// <param name="grade">The grade of the hour and weather.</param>
    /// <returns>The grade to composite with.</returns>
    public ColorGrade Apply(in ColorGrade grade) => grade with
    {
        Gain = grade.Gain * this.Gain,
        Lift = grade.Lift * this.Lift,
        Saturation = grade.Saturation * this.Saturation,
    };
}
