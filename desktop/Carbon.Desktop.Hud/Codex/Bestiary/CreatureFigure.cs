// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.ArtPixels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Codex.Bestiary;

/// <summary>A creature's drawing in the codex: itself once met, before that only its shape in one tone.</summary>
internal static class CreatureFigure
{
    private static readonly ColorRgba s_unmet = new(0x2A, 0x35, 0x48, 255);

    /// <summary>Draws the creature within <paramref name="side"/> units around <paramref name="center"/>, cut to <paramref name="box"/>.</summary>
    public static void Draw(
        GeometryBatch batch, IVectorArtLibrary art, ushort archetypeId, bool met, Vector2 center, float side, in RectangleF box, float time)
    {
        if (!art.TryGetMonster(archetypeId, out CompiledVectorRig? rig) || rig is null)
        {
            return;
        }

        // The veil cuts what is queued, so the scope holds both.
        using ArtPixelScope scope = InterfaceArt.Scope(batch);
        int mark = batch.BeginVeil();
        InterfaceArt.Portrait(batch, rig, center, side, art, met ? time : 0f);
        if (!met)
        {
            batch.EndVeil(mark, box.Y, box.Bottom, s_unmet, 1f);
        }
    }
}
