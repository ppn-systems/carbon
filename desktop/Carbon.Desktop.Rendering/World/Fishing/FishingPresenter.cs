// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>Paints a <see cref="FishingScene"/> over the fisher it belongs to: the water's rings, the line, the float and the catch.</summary>
internal static class FishingPresenter
{
    private const float RingEvery = 2.4f;
    private const float BiteRingEvery = 0.5f;
    private const float LandingSeconds = 0.5f;
    private static readonly ColorRgba s_ring = new(225, 242, 255, 190);
    private static readonly Vector2 s_hands = new(0f, -14f);

    /// <summary>Draws the cast; <paramref name="tip"/> is where the rod's tip was just drawn.</summary>
    public static void Draw(GeometryBatch batch, IVectorArtLibrary? art, in FishingScene scene, Vector2 tip, Vector2 fisher)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!scene.Shows)
        {
            return;
        }

        bool detailed = batch.MinLineThickness > 0f;
        if (scene.Leap >= 0f)
        {
            if (art is not null && art.TryGetItem(scene.ItemId, out CompiledItemVectorArt? fish))
            {
                FishingCatchPainter.Draw(batch, fish, scene.Water, fisher + s_hands, scene.Leap, detailed);
            }

            return;
        }

        float px = PixelGround.Pixel(batch);
        if (scene.Reel >= 0f)
        {
            Vector2 back = Vector2.Lerp(scene.Water, tip, scene.Reel);
            FishingLinePainter.Draw(batch, tip, back, 0f);
            FishingFloatPainter.Draw(batch, back, 0, afloat: false);
            return;
        }

        bool flying = scene.Flight < 1f;
        Vector2 point = flying ? FishingFloat.Cast(tip, scene.Water, scene.Flight) : scene.Water;
        if (detailed && !flying)
        {
            Rings(batch, in scene);
        }

        // The line ends on the float's top, wherever it rides.
        Vector2 top = point + new Vector2(0f, (scene.Under - FishingFloatPainter.Above) * px);
        FishingLinePainter.Draw(batch, tip, top, scene.Bite ? 0f : flying ? 1f - scene.Flight : 1f);
        FishingFloatPainter.Draw(batch, point, flying ? 0 : scene.Under, afloat: !flying);
        if (scene.Bite)
        {
            FishingBitePainter.Draw(batch, scene.Water, fisher, scene.Age, scene.Still);
        }
    }

    // Quick rings at a bite, a slow broken one while waiting, one wide one where the float lands.
    private static void Rings(GeometryBatch batch, in FishingScene scene)
    {
        float every = scene.Bite ? BiteRingEvery : RingEvery;
        float lasts = scene.Bite ? BiteRingEvery : RingEvery * 0.6f;
        float age = scene.Age % every;
        float landed = scene.Still ? scene.Age : scene.Age - FishingFloat.FlightSeconds;
        if (!scene.Bite && landed < LandingSeconds)
        {
            lasts = LandingSeconds;
            age = landed;
        }

        if (age >= lasts)
        {
            return;
        }

        float p = age / lasts;
        float spread = scene.Still ? 0.5f : p;
        ColorRgba colour = s_ring.WithAlpha((byte)(s_ring.A * (1f - p)));
        BrokenRing.Draw(batch, scene.Water, 5f + (spread * 11f), 3f + (spread * 6f), colour, 0.3f);
    }
}
