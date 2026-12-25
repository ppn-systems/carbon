// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Maps.Hydrology;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>A flock over the land at a moment.</summary>
/// <param name="Number">Which flock it is, for its formation and wings.</param>
/// <param name="Leader">Where its first bird flies, in the world.</param>
/// <param name="Birds">Its birds, three to five.</param>
internal readonly record struct Flock(int Number, Vector2 Leader, int Birds);

/// <summary>
/// The birds over the plains, the coast and the savanna: which flocks fly where, a pure function of time. They live in
/// the world and cross it eastward, so a viewer who stands still sees about one group a minute. Cosmetic only.
/// </summary>
internal static class AmbientLife
{
    /// <summary>Speed of a flock in world units a second.</summary>
    public const float Speed = 42f;

    /// <summary>The world is cut into bands this tall, one flock a minute in each.</summary>
    public const float BandHeight = 420f;

    /// <summary>The most birds of a flock.</summary>
    public const int MaxBirds = 5;

    /// <summary>A flock passes a point once in this many seconds.</summary>
    public const float Seconds = 60f;

    // How far behind its leader the last bird of a flock flies.
    private const float Trail = 48f;

    /// <summary>Gets where a bird's shadow falls from it: four tiles south-east.</summary>
    public static Vector2 ShadowOffset(float tileSize) => new(tileSize * 2.83f, tileSize * 2.83f);

    /// <summary>Gets how much birdlife the hour and weather allow: 0 at night and in heavy rain, 1 on a clear day.</summary>
    /// <param name="night">Darkness, 0 (noon) to 1 (midnight).</param>
    /// <param name="rain">Rain intensity, 0..1.</param>
    public static float DayActivity(float night, float rain) =>
        Math.Clamp(1f - (night * 1.6f), 0f, 1f) * Math.Clamp(1f - (rain * 1.5f), 0f, 1f);

    /// <summary>Gets whether flocks are seen at all: not in a cave, nor a town (which has its own), nor by a diver.</summary>
    public static bool Seen(WorldKind kind, SwimState swim) =>
        WorldSceneRenderer.HasBiomeLook(kind) && swim != SwimState.Diving;

    /// <summary>Gets whether flocks cross a land.</summary>
    public static bool Flies(BiomeKind? land) => land is BiomeKind.LushPlains or BiomeKind.BeachSand or BiomeKind.Savanna;

    /// <summary>Lists the flocks that reach the view at <paramref name="time"/>.</summary>
    /// <returns>How many were written; never more than the span holds.</returns>
    public static int FlocksIn(in RectangleF view, float time, Span<Flock> flocks)
    {
        const float Period = Speed * Seconds;
        const float Margin = 96f;
        int count = 0;
        int firstBand = (int)MathF.Floor((view.Y - Margin) / BandHeight);
        int lastBand = (int)MathF.Floor((view.Y + view.Height + Margin) / BandHeight);
        for (int band = firstBand; band <= lastBand && count < flocks.Length; band++)
        {
            // Where the flock of this band stands now, then every period to the east.
            float along = (AmbientAnimator.Hash01(201u, band) * Period) + (time * Speed);
            int first = (int)MathF.Ceiling((view.X - Margin - along) / Period);
            int last = (int)MathF.Floor((view.X + view.Width + Margin + Trail - along) / Period);
            for (int turn = first; turn <= last && count < flocks.Length; turn++)
            {
                int number = unchecked((band * 521) + (turn * 61));
                float y = (band * BandHeight) + (BandHeight * (0.2f + (0.6f * AmbientAnimator.Hash01(202u, number))));
                Vector2 leader = new(along + (turn * Period), y);
                leader.Y += MathF.Sin((time * 0.27f) + number) * 14f;
                if (leader.Y < view.Y - Margin || leader.Y > view.Y + view.Height + Margin)
                {
                    continue;
                }

                flocks[count++] = new Flock(number, leader, 3 + (int)(AmbientAnimator.Hash01(203u, number) * (MaxBirds - 2)));
            }
        }

        return count;
    }

    /// <summary>Gets where bird <paramref name="bird"/> of a flock flies.</summary>
    public static Vector2 PlaceOf(in Flock flock, int bird, float time) => flock.Leader + BirdFlight.Place(flock.Number, bird, time);
}
