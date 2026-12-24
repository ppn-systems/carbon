// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Water;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Water;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The underwater post-filter over the world, under the rest of the HUD (ADR-032).</summary>
internal sealed class UnderwaterVeilElement(HudSurface surface) : HudElementView
{
    // The hour taken while no server has sent one.
    private const float Noon = 12f;

    internal override HudElement Element => HudElement.UnderwaterVeil;

    // The setting comes with the art-direction round; until then motion is not reduced.
    private static bool ReduceMotion => false;

    internal override void DrawGeometry(in HudFrame f)
    {
        WaterView water = f.World.LocalWater;
        UnderwaterLook look = UnderwaterLook.For(in water, Atmosphere.NightDepthAt(f.World.AuthoritativeTimeHour ?? Noon));
        UiSettings settings = surface.Settings;
        int artPixel = Math.Max(2, PixelArtPolicy.Resolve(settings.PixelArtMode, settings.PixelScaleChoice, f.ViewportHeight));
        VeilMotion motion = new(f.AnimTime, artPixel, settings.EffectiveGraphicsQuality != GraphicsQuality.Low, ReduceMotion);
        UnderwaterFilterWidget.DrawGeometry(f.Geometry, in look, f.ViewportWidth, f.ViewportHeight, in motion);
    }
}
