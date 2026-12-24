// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.Hud.PlayerFrame;

/// <summary>
/// A copy of a body rig without its legs, so a portrait box frames head and shoulders without clipping anything. Built
/// once for the rig it was last asked for.
/// </summary>
internal sealed class PortraitBust
{
    private CompiledVectorRig? _source;
    private CompiledVectorRig? _bust;

    /// <summary>Gets the bust of <paramref name="rig"/>.</summary>
    public CompiledVectorRig Of(CompiledVectorRig rig)
    {
        ArgumentNullException.ThrowIfNull(rig);
        if (ReferenceEquals(rig, _source) && _bust is not null)
        {
            return _bust;
        }

        List<CompiledVectorShape> shapes = new(rig.Shapes.Length);
        foreach (CompiledVectorShape shape in rig.Shapes)
        {
            if (shape.Bone is not (VectorBoneId.LegLeft or VectorBoneId.LegRight))
            {
                shapes.Add(shape);
            }
        }

        Vector2[] pivots = new Vector2[(int)VectorBoneId.Count];
        for (int i = 0; i < pivots.Length; i++)
        {
            pivots[i] = rig.GetBonePivot((VectorBoneId)i);
        }

        _source = rig;
        _bust = new CompiledVectorRig(
            rig.Id,
            rig.Title,
            rig.Level,
            rig.AccentColor,
            rig.DesignHeight,
            rig.WorldHeight,
            rig.HeadTopOffset,
            rig.SouthGrip,
            rig.SideGrip,
            rig.NorthGrip,
            pivots,
            [.. shapes],
            [],
            rig.SupportsModularHuman)
        {
            TorsoWidthScale = rig.TorsoWidthScale,
        };
        return _bust;
    }
}
