// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Fishing.Painters;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>
/// Paints a <see cref="CastScene"/> over the fisher it belongs to, in order from the water up: shadow, rings, line, float,
/// catch. It knows the fisher only by where they stand and where their rod's tip was drawn, and keeps the float off their
/// head (<see cref="HeadClearance"/>).
/// </summary>
internal static class FishingPresenter
{
    private const float MouthOffset = 6f;

    /// <summary>Draws the cast.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="art">The art of the fish.</param>
    /// <param name="scene">The cast this frame.</param>
    /// <param name="tip">Where the rod's tip was just drawn.</param>
    /// <param name="fisher">The fisher's position.</param>
    /// <param name="rarity">The rarity of the fish of a catch.</param>
    public static void Draw(GeometryBatch batch, IVectorArtLibrary? art, in CastScene scene, Vector2 tip, Vector2 fisher, ItemRarity rarity)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!scene.Shows)
        {
            return;
        }

        CastScene shown = HeadClearance.Of(in scene, fisher);
        bool cleared = shown.Water != scene.Water;
        CastBeat beat = shown.Beat;
        CompiledItemVectorArt? fish = null;
        if (beat.Moment is CastMoment.Lift or CastMoment.Hold && art is not null)
        {
            _ = art.TryGetItem(scene.ItemId, out fish);
        }

        if (beat.Moment == CastMoment.Hold)
        {
            if (fish is not null)
            {
                FishingCatchPainter.DrawHeld(batch, fish, in shown, fisher, rarity);
            }

            return;
        }

        bool detailed = batch.MinLineThickness > 0f;
        if (detailed)
        {
            Vector2 away = shown.Water - fisher;
            away = away.LengthSquared() > 1f ? Vector2.Normalize(away) : Vector2.UnitY;
            FishShadowPainter.Draw(batch, in shown, away, rarity);
            FishingWaterPainter.Draw(batch, in shown);
        }

        FloatPose pose = CastFloat.Of(in shown, tip, fisher);
        float share = beat.Moment == CastMoment.Lift ? FishingCatchPainter.LeapShare(beat.Progress) : -1f;
        if (beat.Moment == CastMoment.Snap)
        {
            float curl = shown.Still ? 0.6f : Math.Min(1f, beat.Age * 4f);
            FishingLinePainter.DrawLoose(batch, tip, curl, shown.Water.X >= fisher.X ? 1f : -1f);
        }
        else
        {
            // The line ends on the float's top, wherever it rides, or in the mouth of a fish in the air.
            Vector2 end = share >= 0f
                ? FishingCatchPainter.Leap(shown.Water, fisher, share, shown.Size) + new Vector2(0f, -MouthOffset)
                : FishingFloatPainter.Top(batch, in pose);
            LinePose line = CastLine.Of(in shown, tip, end);
            if (cleared && share < 0f)
            {
                line = HeadClearance.Past(in line, tip, fisher);
            }

            FishingLinePainter.Draw(batch, tip, in line);
        }

        FishingFloatPainter.Draw(batch, in pose);

        if (share >= 0f && fish is not null)
        {
            FishingCatchPainter.DrawLeap(batch, fish, in shown, fisher, share);
        }
    }

    /// <summary>
    /// Draws the mark of a bite over the float, the angler's alone to see (ADR-153 D10): nothing outside a bite.
    /// </summary>
    public static void DrawBiteMark(GeometryBatch batch, in CastScene scene, Vector2 fisher)
    {
        if (scene.Beat.Moment == CastMoment.Bite)
        {
            FishingBitePainter.Draw(batch, HeadClearance.Of(in scene, fisher).Water, fisher, scene.Beat.Age, scene.Still);
        }
    }
}
