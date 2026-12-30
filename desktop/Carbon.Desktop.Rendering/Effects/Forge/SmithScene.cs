// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Outcomes;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>One frame of the stage as its painters see it: the shaken canvas, the item on the anvil and the time.</summary>
/// <param name="Canvas">The stage, already nudged by a blow's shake.</param>
/// <param name="Item">The item's picture.</param>
/// <param name="At">Where it stands.</param>
/// <param name="Dip">Cells the item gives under a blow.</param>
/// <param name="Time">Seconds into the phase.</param>
/// <param name="Rim">The forge rim or aura colour around the item; transparent for none.</param>
/// <param name="Style">The player's settings.</param>
internal readonly record struct SmithScene(
    StageCanvas Canvas,
    ItemCells Item,
    SmithAnchors At,
    int Dip,
    float Time,
    ColorRgba Rim,
    StageStyle Style)
{
    /// <summary>Paints the hammer in <paramref name="pose"/>, down with the item when a blow dips it.</summary>
    public void PaintHammer(HammerPose pose)
    {
        StageCanvas canvas = this.Canvas;
        SmithHand.Paint(in canvas, pose, this.At.ContactRow + this.Dip);
    }

    /// <summary>Paints the item through <paramref name="shade"/>, <paramref name="rise"/> cells above its place.</summary>
    public void PaintItem<TShade>(in TShade shade, int rise = 0)
        where TShade : struct, ICellShade
    {
        StageCanvas canvas = this.Canvas;
        ItemCellPainter.Paint(in canvas, this.Item, this.At.ItemColumn, this.At.ItemRow + this.Dip - rise, this.Rim, in shade);
    }
}
