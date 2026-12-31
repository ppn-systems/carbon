// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters.Face;

/// <summary>
/// The hairstyles of a modular character, in two layers: one behind the body and one over the face.
/// </summary>
internal static class HairRenderer
{
    /// <summary>Draws what hangs behind the body; a hat never cuts it.</summary>
    internal static void DrawBehind(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose headPose,
        Vector2 origin,
        float sx,
        float sy,
        RigView view,
        in CharacterPalette palette,
        float hitFlash)
    {
        PartPainter painter = new(batch, rig.GetBonePivot(VectorBoneId.Head), in headPose, origin, sx, sy, hitFlash);
        painter.Draw(HairModels.Behind(palette.HairPart, view), Colours(in palette));
    }

    /// <summary>Draws the cap and fringe, cut off above <paramref name="hairLine"/> where headgear covers them.</summary>
    internal static void DrawOver(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose headPose,
        Vector2 origin,
        float sx,
        float sy,
        RigView view,
        float hairLine,
        in CharacterPalette palette,
        float hitFlash)
    {
        PartPainter painter = new(batch, rig.GetBonePivot(VectorBoneId.Head), in headPose, origin, sx, sy, hitFlash) { CutAbove = hairLine };
        painter.Draw(HairModels.Over(palette.HairPart, view), Colours(in palette));
    }

    private static PartColours Colours(in CharacterPalette palette) =>
        new(palette.Hair, palette.Skin, ShadeRamp.For(palette.Hair).Bottom, palette.HairHighlight, palette.SkinShadow);
}
