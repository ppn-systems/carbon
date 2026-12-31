// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>
/// What a cast does to the water: the ring and drops where the float lands, the slow ring of a waiting float, the tiny
/// one of a nibble, the quick rings and crown of a bite, and the splash where a fish breaks out or a float sinks. Low
/// draws none of it; with motion reduced a ring stands still and no drop flies.
/// </summary>
internal static class FishingWaterPainter
{
    private const float RingEvery = 2.4f;
    private const float BiteRingEvery = 0.45f;
    /// <summary>How long the ring of a float that has just landed shows.</summary>
    public const float LandingSeconds = 0.55f;
    private const float SplashSeconds = 0.4f;
    private const float FightSplashEvery = 1.1f;

    // The widest crown of drops, that of a fish breaking out, and how far past its reach a drop is flung.
    private const float LeapCrown = 15f;
    private const float Flung = 1.35f;

    /// <summary>How far to either side of its float the widest thing drawn on the water reaches, a drop's width with it.</summary>
    public const float WidestAside = (LeapCrown * Flung) + 1.5f;

    /// <summary>How far above and below its float the widest ring reaches.</summary>
    public const float RingRise = 10f;

    private static readonly ColorRgba s_ring = new(225, 242, 255, 200);
    private static readonly ColorRgba s_drop = new(214, 236, 255, 240);
    private static readonly ColorRgba s_dropDeep = new(150, 196, 240, 235);

    /// <summary>Draws the water of one moment.</summary>
    public static void Draw(GeometryBatch batch, in CastScene scene)
    {
        CastBeat beat = scene.Beat;
        Vector2 at = scene.Water;
        bool still = scene.Still;
        switch (beat.Moment)
        {
            case CastMoment.Wait:
                if (beat.Age < LandingSeconds)
                {
                    Landing(batch, at, beat.Age, still);
                }
                else
                {
                    float round = beat.Age % RingEvery;
                    float lasts = RingEvery * 0.6f;
                    if (still)
                    {
                        Ring(batch, at, 9f, 0.5f, 0f);
                    }
                    else if (round < lasts)
                    {
                        Ring(batch, at, 5f + (round / lasts * 11f), round / lasts, 0f);
                    }
                }

                break;
            case CastMoment.Nibble:
                Ring(batch, at, 4f + (beat.Progress * 5f), beat.Progress * 0.7f, 1.3f);
                break;
            case CastMoment.Bite:
                if (still)
                {
                    Ring(batch, at, 10f, 0.2f, 0.3f);
                    break;
                }

                float quick = beat.Age % BiteRingEvery / BiteRingEvery;
                Ring(batch, at, 5f + (quick * 13f), quick, 0.3f);
                Ring(batch, at, 5f + ((quick + 0.5f) % 1f * 13f), (quick + 0.5f) % 1f, 2.1f);
                if (beat.Age < SplashSeconds)
                {
                    Crown(batch, at, beat.Age / SplashSeconds, 13f, 16f);
                }

                break;
            case CastMoment.Fight:
                if (still)
                {
                    Ring(batch, at, 10f, 0.2f, 0.3f);
                    break;
                }

                float churn = beat.Age % BiteRingEvery / BiteRingEvery;
                Ring(batch, at, 5f + (churn * 14f), churn, 0.3f);
                Ring(batch, at, 5f + ((churn + 0.5f) % 1f * 14f), (churn + 0.5f) % 1f, 2.1f);
                float leap = beat.Age % FightSplashEvery;
                if (leap < SplashSeconds)
                {
                    Crown(batch, at, leap / SplashSeconds, 11f, 14f);
                }

                break;
            case CastMoment.Lift when !still && beat.Progress >= CastStory.BreakShare:
                float since = (beat.Progress - CastStory.BreakShare) * CastStory.LiftSeconds;
                if (since < SplashSeconds)
                {
                    Ring(batch, at, 7f + (since / SplashSeconds * 13f), since / SplashSeconds, 0.9f);
                    Crown(batch, at, since / SplashSeconds, LeapCrown, 20f);
                }

                break;
            case CastMoment.Snap when !still && beat.Progress is > 0.55f:
                float sinking = (beat.Progress - 0.55f) / 0.45f;
                Ring(batch, at, 8f + (sinking * 10f), sinking, 1.7f);
                break;
            case CastMoment.None:
            case CastMoment.Throw:
            case CastMoment.Lift:
            case CastMoment.Hold:
            case CastMoment.Empty:
            case CastMoment.Snap:
            case CastMoment.CalledOff:
            default:
                break;
        }
    }

    private static void Landing(GeometryBatch batch, Vector2 at, float age, bool still)
    {
        float p = age / LandingSeconds;
        Ring(batch, at, still ? 8f : 5f + (p * 10f), still ? 0.4f : p, 0.3f);
        if (!still && age < SplashSeconds)
        {
            Crown(batch, at, age / SplashSeconds, 9f, 10f);
        }
    }

    // A broken 2:1 ring, fading as it goes.
    private static void Ring(GeometryBatch batch, Vector2 at, float radius, float faded, float turn) =>
        BrokenRing.Draw(batch, at, radius, radius * 0.5f, s_ring.WithAlpha((byte)(s_ring.A * (1f - Math.Clamp(faded, 0f, 1f)))), turn);

    // Six drops thrown up and out, the far ones behind the near ones.
    private static void Crown(GeometryBatch batch, Vector2 at, float p, float reach, float height)
    {
        float px = PixelGround.Pixel(batch);
        for (int i = 0; i < 6; i++)
        {
            float angle = (i * MathF.Tau / 6f) + 0.5f;
            (float sin, float cos) = MathF.SinCos(angle);
            float lift = MathF.Sin(MathF.PI * p) * height * (i % 2 == 0 ? 1f : 0.65f);
            Vector2 drop = at + new Vector2(cos * reach * (Flung - 1f + p), (sin * reach * 0.4f * (Flung - 1f + p)) - lift);
            int rows = p < 0.6f ? 2 : 1;
            PixelGround.Block(batch, px, (int)MathF.Round(drop.X / px), (int)MathF.Round(drop.Y / px), 1, rows, i % 2 == 0 ? s_drop : s_dropDeep);
        }
    }
}
