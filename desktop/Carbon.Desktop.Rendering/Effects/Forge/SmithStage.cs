// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>
/// The place forge and repair share: it sets the backdrop and the anvil for one frame, shaken by the blow, and hands back
/// the scene the painters work on.
/// </summary>
internal static class SmithStage
{
    /// <param name="batch">The frame's batch.</param>
    /// <param name="frame">What the stage is drawn from.</param>
    /// <param name="item">The picture of the item on the anvil.</param>
    /// <param name="beat">The hammer now, and what its blow pushes.</param>
    /// <param name="time">Seconds into the phase.</param>
    /// <param name="light">The colour of the forge's light.</param>
    /// <param name="rim">The ring around the item; transparent for none.</param>
    public static SmithScene Set(
        GeometryBatch batch, in SmithStageFrame frame, ItemCells item, in HammerBeat beat, float time, ColorRgba light, ColorRgba rim)
    {
        StageStyle style = frame.Style;
        StageCanvas canvas = new(batch, frame.Stage);
        SmithyBackdrop.Paint(in canvas, light, frame.Time, in style);
        StageCanvas shaken = canvas.Shifted(beat.Shake, beat.Shake);
        AnvilArt.Paint(in shaken);
        return new SmithScene(shaken, item, SmithAnchors.For(item), beat.Dip, time, rim, style);
    }
}
