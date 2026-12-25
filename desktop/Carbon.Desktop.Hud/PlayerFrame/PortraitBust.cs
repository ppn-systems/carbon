// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.Hud.PlayerFrame;

/// <summary>
/// A body rig without its legs, so a portrait box frames head and shoulders without clipping anything. Built once for
/// the rig it was last asked for.
/// </summary>
internal sealed class PortraitBust
{
    private CompiledVectorRig? _source;
    private CompiledVectorRig? _bust;

    /// <summary>Gets the bust of <paramref name="rig"/>.</summary>
    public CompiledVectorRig Of(CompiledVectorRig rig)
    {
        ArgumentNullException.ThrowIfNull(rig);
        if (!ReferenceEquals(rig, _source) || _bust is null)
        {
            _source = rig;
            _bust = rig.Without(VectorBoneId.LegLeft, VectorBoneId.LegRight);
        }

        return _bust;
    }
}
