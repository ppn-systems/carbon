// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.VectorArt.Rendering.Rigs;

/// <summary>Which of a rig's shape lists one draw takes.</summary>
internal static class RigShapeChoice
{
    /// <summary>
    /// A phased boss swaps its whole list, and a rig with a night look takes it after dark; the Low preset keeps the
    /// palette and leaves the tagged shapes out.
    /// </summary>
    public static CompiledVectorShape[] Of(CompiledVectorRig rig, RigOverlay overlays, bool full)
    {
        if (rig.ArtFor(RigOverlayPainter.PhaseOf(overlays)) is { } phase)
        {
            return full ? phase.Shapes : phase.LowShapes;
        }

        if ((overlays & RigOverlay.AfterDark) != 0 && rig.Night is { } night)
        {
            return full ? night.Shapes : night.LowShapes;
        }

        return full ? rig.Shapes : rig.LowShapes;
    }
}
