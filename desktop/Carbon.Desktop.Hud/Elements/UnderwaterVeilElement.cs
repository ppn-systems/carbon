// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Water;
using Carbon.Desktop.Rendering.Water;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The underwater post-filter over the world, under the rest of the HUD (ADR-032).</summary>
internal sealed class UnderwaterVeilElement : HudElementView
{
    internal override HudElement Element => HudElement.UnderwaterVeil;

    internal override void DrawGeometry(in HudFrame f)
    {
        WaterView water = f.World.LocalWater;
        UnderwaterLook look = UnderwaterLook.For(in water);
        UnderwaterFilterWidget.DrawGeometry(f.Geometry, in look, f.ViewportWidth, f.ViewportHeight, f.AnimTime);
    }
}
