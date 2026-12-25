// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Veil over the world while the player is down (ADR-031), clear around the body.</summary>
internal sealed class DeathVeilElement(HudSurface surface) : HudElementView
{
    internal override HudElement Element => HudElement.DeathVeil;

    internal override void DrawGeometry(in HudFrame f)
    {
        // The camera follows the hero, so the middle of the screen is the body unless the scene says otherwise.
        Vector2 body = f.PlayerCanvasPos ?? new Vector2(f.ViewportWidth * 0.5f, f.ViewportHeight * 0.5f);
        float tile = WorldGenerationConfig.DefaultTileSize * CameraRig2D.RestingZoom / surface.Resources.UiScale.Scale;
        DeathVeil.Draw(f.Geometry, f.ViewportWidth, f.ViewportHeight, body, tile, surface.Death.VeilOpacity);
    }
}
