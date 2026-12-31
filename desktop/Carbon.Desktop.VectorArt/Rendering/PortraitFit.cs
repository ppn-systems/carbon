// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>Where a rig stands and how tall it is drawn so that it sits centred inside a square portrait box.</summary>
internal static class PortraitFit
{
    private const float FilledShare = 0.78f;
    private const float SmallestSpan = 10f;

    public static (Vector2 Foot, float Height) Of(CompiledVectorRig rig, Vector2 boxCenter, float boxSize, Direction8 direction)
    {
        Vector4 bounds = RigPoser.ViewOf(direction) switch
        {
            RigView.Back => rig.NorthPortraitBounds,
            RigView.Side => rig.SidePortraitBounds,
            RigView.Front or _ => rig.SouthPortraitBounds,
        };
        float spanW = MathF.Max(SmallestSpan, bounds.Z - bounds.X);
        float spanH = MathF.Max(SmallestSpan, bounds.W - bounds.Y);
        float fitScale = boxSize * FilledShare / MathF.Max(spanW, spanH);
        float centreX = (bounds.X + bounds.Z) * 0.5f;
        float centreY = (bounds.Y + bounds.W) * 0.5f;
        Vector2 foot = new(boxCenter.X - (centreX * fitScale), boxCenter.Y - (centreY * fitScale));
        return (foot, fitScale * rig.DesignHeight);
    }
}
