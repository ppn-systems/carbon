// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Status.Water;
using Carbon.Desktop.Rendering.Water;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>The underwater post-filter over the world, under the rest of the HUD (ADR-032).</summary>
internal sealed class UnderwaterVeilElement(HudSurface surface, IWorldTerrainView terrain) : HudElementView
{
    internal override void DrawGeometry(in HudFrame f)
    {
        WaterView water = terrain.LocalWater;
        UnderwaterLook look = UnderwaterLook.For(in water, f.NightDepth);
        UiSettings settings = surface.Settings;
        VeilMotion motion = new(f.AnimTime, surface.QualityInUse != GraphicsQuality.Low, settings.Display.ReduceMotion);
        UnderwaterFilterWidget.DrawGeometry(f.Geometry, in look, f.ViewportWidth, f.ViewportHeight, in motion);
    }
}
