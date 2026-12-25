// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Water;
using Carbon.Desktop.Rendering.Water;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The underwater post-filter over the world, under the rest of the HUD (ADR-032).</summary>
internal sealed class UnderwaterVeilElement(HudSurface surface) : HudElementView
{
    internal override HudElement Element => HudElement.UnderwaterVeil;

    internal override void DrawGeometry(in HudFrame f)
    {
        WaterView water = f.World.LocalWater;
        UnderwaterLook look = UnderwaterLook.For(in water, f.NightDepth);
        UiSettings settings = surface.Settings;
        int artPixel = Math.Max(2, PixelArtPolicy.Resolve(settings.Display.PixelArtMode, settings.Display.PixelScaleChoice, f.ViewportHeight));
        VeilMotion motion = new(f.AnimTime, artPixel, surface.QualityInUse != GraphicsQuality.Low, settings.Display.ReduceMotion);
        UnderwaterFilterWidget.DrawGeometry(f.Geometry, in look, f.ViewportWidth, f.ViewportHeight, in motion);
    }
}
